import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, effect, inject, resource, signal, viewChild } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucideBold, lucideLink, lucideList, lucideMail, lucidePlus, lucideSend, lucideX } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmCheckboxImports } from '@spartan-ng/helm/checkbox';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { HlmTextareaImports } from '@spartan-ng/helm/textarea';
import { debounceTime, startWith } from 'rxjs';
import { Api } from '../../../core/api/api';
import { adminCancelMailing } from '../../../core/api/fn/admin-mailings/admin-cancel-mailing';
import { adminCreateMailing } from '../../../core/api/fn/admin-mailings/admin-create-mailing';
import { adminGetMailing } from '../../../core/api/fn/admin-mailings/admin-get-mailing';
import { adminListMailings } from '../../../core/api/fn/admin-mailings/admin-list-mailings';
import { adminMailingAudiences } from '../../../core/api/fn/admin-mailings/admin-mailing-audiences';
import { adminPreviewMailing } from '../../../core/api/fn/admin-mailings/admin-preview-mailing';
import { adminSendTestMailing } from '../../../core/api/fn/admin-mailings/admin-send-test-mailing';
import { adminListUsers } from '../../../core/api/functions';
import { AdminUserDto } from '../../../core/api/models/admin-user-dto';
import { MailContentDto } from '../../../core/api/models/mail-content-dto';
import { MailingAudience } from '../../../core/api/models/mailing-audience';
import { MailingDetailsDto } from '../../../core/api/models/mailing-details-dto';
import { MailingDto } from '../../../core/api/models/mailing-dto';
import { problemMessage } from '../../../core/http/problem';
import { ConfirmDelete } from '../../../shared/confirm-delete';
import { ErrorAlert } from '../../../shared/error-alert';
import { AdminNav } from '../admin-nav';

export const AUDIENCE_LABELS: Record<MailingAudience, string> = {
  All: 'Все пользователи',
  Selected: 'Выбранные',
  Supporters: 'Поддержали проект',
  Blocked: 'Заблокированные',
};

const STATUS_LABELS: Record<string, string> = { Sending: 'отправляется', Done: 'отправлена', Cancelled: 'остановлена' };

/**
 * Вставка разметки в текст письма вокруг выделения: **жирный**, [текст](ссылка), список «- ».
 * Возвращает новый текст и где поставить курсор.
 */
export function insertMarkup(text: string, start: number, end: number, kind: 'bold' | 'link' | 'list'): { text: string; cursor: number } {
  const selected = text.slice(start, end);
  let piece: string;
  if (kind === 'bold') piece = `**${selected || 'жирный текст'}**`;
  else if (kind === 'link') piece = `[${selected || 'текст ссылки'}](https://owlish.ru)`;
  else piece = (selected || 'первый пункт\nвторой пункт').split('\n').map((l) => (l.startsWith('- ') ? l : `- ${l}`)).join('\n');
  return { text: text.slice(0, start) + piece + text.slice(end), cursor: start + piece.length };
}

/** Рассылки (/admin/mailings): история с прогрессом, остановка, ошибки доставки. */
@Component({
  selector: 'app-admin-mailings',
  imports: [DatePipe, RouterLink, NgIcon, AdminNav, ErrorAlert, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideMail, lucidePlus })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-admin-nav />
      <div class="flex flex-wrap items-center justify-between gap-2">
        <h1 class="text-2xl font-semibold tracking-tight">Рассылки</h1>
        <a hlmBtn size="sm" routerLink="/admin/mailings/new"><ng-icon name="lucidePlus" /> Новая рассылка</a>
      </div>
      <p class="text-muted-foreground -mt-2 text-sm">
        Письма уходят в фоне по одному, с паузой — так почта не примет рассылку за спам. В каждом письме есть ссылка «Отписаться».
      </p>

      @if (mailings.error()) {
        <app-error-alert message="Не удалось загрузить рассылки." />
      }
      <ul class="flex flex-col gap-2">
        @for (m of mailings.value() ?? []; track m.id) {
          <li hlmCard class="gap-2 px-5 py-4">
            <div class="flex flex-wrap items-start gap-2">
              <div class="min-w-0 flex-1">
                <p class="font-medium">{{ m.subject }}</p>
                <p class="text-muted-foreground text-xs">
                  {{ m.createdAt | date: 'dd.MM.yyyy HH:mm' }} · {{ audienceLabels[m.audience] }}{{ m.important ? ' · служебное' : '' }}
                </p>
              </div>
              <span hlmBadge [variant]="m.status === 'Sending' ? 'default' : 'secondary'">{{ statusLabels[m.status] }}</span>
            </div>
            <div class="bg-muted h-2 overflow-hidden rounded-full">
              <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="percent(m)"></div>
            </div>
            <div class="flex flex-wrap items-center gap-3 text-sm">
              <span class="tabular-nums">Отправлено {{ m.sent }} из {{ m.total }}</span>
              @if (+m.failed > 0) {
                <button type="button" class="text-destructive hover:underline" (click)="toggleFailures(m)">Ошибок: {{ m.failed }}</button>
              }
              @if (m.status === 'Sending') {
                <button hlmBtn variant="ghost" size="sm" type="button" class="ms-auto" (click)="cancel(m)">Остановить</button>
              }
            </div>
            @if (failures()?.mailing?.id === m.id) {
              <ul class="bg-destructive/5 flex flex-col gap-1 rounded-xl p-3 text-xs">
                @for (f of failures()!.failures; track f.email) {
                  <li><b>{{ f.email }}</b>: {{ f.error }}</li>
                }
              </ul>
            }
          </li>
        } @empty {
          @if (!mailings.isLoading()) {
            <li class="text-muted-foreground py-10 text-center">Рассылок пока не было.</li>
          }
        }
      </ul>
    </div>
  `,
})
export class AdminMailings {
  private readonly api = inject(Api);

  protected readonly audienceLabels = AUDIENCE_LABELS;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly mailings = resource({ loader: () => this.api.invoke(adminListMailings) });
  protected readonly failures = signal<MailingDetailsDto | null>(null);

  constructor() {
    // Пока что-то отправляется — обновляем прогресс каждые 3 секунды.
    const timer = setInterval(() => {
      if ((this.mailings.value() ?? []).some((m) => m.status === 'Sending')) this.mailings.reload();
    }, 3000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected percent(m: MailingDto): number {
    return +m.total > 0 ? Math.round(((+m.sent + +m.failed) / +m.total) * 100) : 100;
  }

  protected async toggleFailures(m: MailingDto): Promise<void> {
    if (this.failures()?.mailing.id === m.id) {
      this.failures.set(null);
      return;
    }
    this.failures.set(await this.api.invoke(adminGetMailing, { id: m.id }));
  }

  protected async cancel(m: MailingDto): Promise<void> {
    try {
      await this.api.invoke(adminCancelMailing, { id: m.id });
      toast.success('Рассылка остановлена');
      this.mailings.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось остановить рассылку.'));
    }
  }
}

/** Новая рассылка (/admin/mailings/new): конструктор письма, предпросмотр, получатели, тест себе и отправка. */
@Component({
  selector: 'app-admin-mailing-form',
  imports: [
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    ConfirmDelete,
    ErrorAlert,
    HlmButtonImports,
    HlmCardImports,
    HlmCheckboxImports,
    HlmFieldImports,
    HlmInputImports,
    HlmSpinnerImports,
    HlmTextareaImports,
  ],
  providers: [provideIcons({ lucideArrowLeft, lucideBold, lucideLink, lucideList, lucideSend, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" routerLink="/admin/mailings" class="self-start"><ng-icon name="lucideArrowLeft" /> Рассылки</a>
      <h1 class="text-2xl font-semibold tracking-tight">Новая рассылка</h1>

      <!-- Кому -->
      <section hlmCard class="gap-3 py-5">
        <h2 class="px-5 font-semibold">Кому</h2>
        <div class="grid gap-2 px-5 sm:grid-cols-2" role="radiogroup" aria-label="Получатели">
          @for (a of audiences; track a) {
            <button type="button" role="radio" class="flex items-center justify-between gap-2 rounded-2xl border p-3 text-start transition-colors"
                    [attr.aria-checked]="audience() === a" [class]="audience() === a ? 'border-primary bg-primary/5' : 'hover:border-primary/40'"
                    (click)="audience.set(a)">
              <span class="text-sm font-medium">{{ audienceLabels[a] }}</span>
              <span class="text-muted-foreground text-sm tabular-nums">{{ countFor(a) }}</span>
            </button>
          }
        </div>

        @if (audience() === 'Selected') {
          <div class="flex flex-col gap-2 px-5">
            <input hlmInput type="search" class="h-10" placeholder="Найти по email" aria-label="Найти по email" [ngModel]="search()" (ngModelChange)="search.set($event)" />
            @if (found.value(); as page) {
              <ul class="flex max-h-56 flex-col overflow-y-auto rounded-2xl border">
                @for (u of page.items; track u.id) {
                  <li class="flex items-center gap-2 border-b px-3 py-2 text-sm last:border-b-0">
                    <span class="min-w-0 flex-1 truncate">{{ u.email }}</span>
                    @if (u.isSupporter) { <span class="text-rose-500" title="Поддержал(а)">♥</span> }
                    @if (picked().has(u.id)) {
                      <button hlmBtn variant="ghost" size="sm" type="button" (click)="unpick(u.id)">Убрать</button>
                    } @else {
                      <button hlmBtn variant="outline" size="sm" type="button" (click)="pick(u)">Добавить</button>
                    }
                  </li>
                } @empty {
                  <li class="text-muted-foreground px-3 py-4 text-center text-sm">Никого не нашли.</li>
                }
              </ul>
            }
            @if (picked().size > 0) {
              <div class="flex flex-wrap gap-1.5">
                @for (u of pickedList(); track u.id) {
                  <span class="bg-primary/10 inline-flex items-center gap-1 rounded-full py-1 ps-3 pe-1 text-sm">
                    {{ u.email }}
                    <button type="button" class="hover:bg-primary/20 rounded-full p-1" [attr.aria-label]="'Убрать ' + u.email" (click)="unpick(u.id)"><ng-icon name="lucideX" /></button>
                  </span>
                }
              </div>
            }
          </div>
        }

        <div class="flex flex-col gap-2 px-5 text-sm">
          <label class="flex items-start gap-3">
            <hlm-checkbox [checked]="onlyConfirmed()" (checkedChange)="onlyConfirmed.set($event)" />
            <span>Только подтверждённые адреса <span class="text-muted-foreground block text-xs">Неподтверждённых: {{ counts.value()?.unconfirmed ?? '…' }} — среди них бывают опечатки, письма на такие адреса не дойдут.</span></span>
          </label>
          <label class="flex items-start gap-3">
            <hlm-checkbox [checked]="important()" (checkedChange)="important.set($event)" />
            <span>Служебное письмо <span class="text-muted-foreground block text-xs">Уйдёт и тем, кто отписался ({{ counts.value()?.unsubscribed ?? '…' }}). Только для важного: изменения правил, безопасность аккаунта.</span></span>
          </label>
        </div>
      </section>

      <div class="grid gap-4 lg:grid-cols-2">
        <!-- Конструктор -->
        <section hlmCard class="gap-3 py-5">
          <h2 class="px-5 font-semibold">Письмо</h2>
          <form [formGroup]="form" class="px-5" novalidate>
            <div hlmFieldGroup>
              <div hlmField>
                <label hlmFieldLabel for="subject">Тема</label>
                <input hlmInput id="subject" formControlName="subject" class="h-11" placeholder="Новое в Owlish: игра «Найди ошибку»" />
                <p hlmFieldDescription>Её видно в списке писем — коротко и по делу.</p>
              </div>
              <div hlmField>
                <label hlmFieldLabel for="title">Заголовок в письме</label>
                <input hlmInput id="title" formControlName="title" class="h-11" placeholder="Встречайте новую игру!" />
              </div>
              <div hlmField>
                <div class="flex flex-wrap items-center gap-1">
                  <label hlmFieldLabel for="body" class="me-auto">Текст</label>
                  <button hlmBtn variant="ghost" size="sm" type="button" title="Жирный" aria-label="Жирный" (click)="markup('bold')"><ng-icon name="lucideBold" /></button>
                  <button hlmBtn variant="ghost" size="sm" type="button" title="Ссылка" aria-label="Ссылка" (click)="markup('link')"><ng-icon name="lucideLink" /></button>
                  <button hlmBtn variant="ghost" size="sm" type="button" title="Список" aria-label="Список" (click)="markup('list')"><ng-icon name="lucideList" /></button>
                </div>
                <textarea #bodyArea hlmTextarea id="body" formControlName="body" rows="10" class="text-base"
                          placeholder="Привет!&#10;&#10;Рассказываем, что нового…"></textarea>
                <p hlmFieldDescription>Пустая строка — новый абзац. **жирный**, [текст](https://ссылка), строки с «- » — список.</p>
              </div>
              <div class="grid gap-4 sm:grid-cols-2">
                <div hlmField>
                  <label hlmFieldLabel for="buttonText">Кнопка (необязательно)</label>
                  <input hlmInput id="buttonText" formControlName="buttonText" class="h-11" placeholder="Открыть Owlish" />
                </div>
                <div hlmField>
                  <label hlmFieldLabel for="buttonUrl">Адрес кнопки</label>
                  <input hlmInput id="buttonUrl" formControlName="buttonUrl" class="h-11" placeholder="https://owlish.ru" inputmode="url" />
                </div>
              </div>
              <div hlmField>
                <label hlmFieldLabel for="note">Приписка мелким шрифтом (необязательно)</label>
                <input hlmInput id="note" formControlName="note" class="h-11" placeholder="P.S. Пишите, чего не хватает, — читаю всё." />
              </div>
            </div>
          </form>
        </section>

        <!-- Предпросмотр -->
        <section hlmCard class="gap-3 py-5 lg:sticky lg:top-20 lg:self-start">
          <div class="flex items-center gap-2 px-5">
            <h2 class="font-semibold">Как увидят</h2>
            @if (previewing()) { <hlm-spinner class="size-4" aria-label="Обновляем" /> }
          </div>
          <div class="px-5">
            <!-- HTML письма вставляется в iframe напрямую (без привязки [srcdoc] — она тянет санитайзер в стартовый бандл). -->
            <iframe #previewFrame title="Предпросмотр письма" class="h-[560px] w-full rounded-2xl border bg-white" [class.hidden]="!preview()"></iframe>
            @if (!preview()) {
              <p class="text-muted-foreground rounded-2xl border border-dashed p-6 text-center text-sm">Заполните тему, заголовок и текст — здесь появится письмо.</p>
            }
          </div>
        </section>
      </div>

      @if (error(); as message) {
        <app-error-alert [message]="message" />
      }

      <div class="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button hlmBtn variant="outline" type="button" class="h-11" [disabled]="busy() || !ready()" (click)="sendTest()">
          <ng-icon name="lucideSend" /> Отправить тест себе
        </button>
        <app-confirm-delete [label]="'Отправить · ' + recipientsLabel()" confirmLabel="Отправить" [destructive]="false"
                            triggerClass="h-11 w-full sm:w-auto" [disabled]="busy() || !ready() || recipientsCount() === 0"
                            [title]="'Отправить письмо «' + form.controls.subject.value + '»?'"
                            [description]="'Получатели: ' + audienceLabels[audience()] + ' — примерно ' + recipientsLabel() + '. Отменить уже отправленные письма нельзя, но рассылку можно остановить.'"
                            (confirmed)="send()" />
      </div>
    </div>
  `,
})
export class AdminMailingForm {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly bodyArea = viewChild<ElementRef<HTMLTextAreaElement>>('bodyArea');
  private readonly previewFrame = viewChild<ElementRef<HTMLIFrameElement>>('previewFrame');

  protected readonly audiences: MailingAudience[] = ['All', 'Supporters', 'Selected', 'Blocked'];
  protected readonly audienceLabels = AUDIENCE_LABELS;
  protected readonly audience = signal<MailingAudience>('All');
  protected readonly onlyConfirmed = signal(false);
  protected readonly important = signal(false);
  protected readonly counts = resource({ loader: () => this.api.invoke(adminMailingAudiences) });

  // Выбор получателей
  protected readonly search = signal('');
  private readonly searchDebounced = toSignal(toObservable(this.search).pipe(debounceTime(300)), { initialValue: '' });
  protected readonly found = resource({
    params: () => (this.audience() === 'Selected' ? { search: this.searchDebounced() } : undefined),
    loader: ({ params }) => this.api.invoke(adminListUsers, { search: params.search.trim() || undefined, pageSize: 20 }),
  });
  protected readonly picked = signal<ReadonlyMap<string, AdminUserDto>>(new Map());
  protected readonly pickedList = computed(() => [...this.picked().values()]);

  protected readonly form = inject(NonNullableFormBuilder).group({
    subject: ['', [Validators.required, Validators.maxLength(150)]],
    title: ['', [Validators.required, Validators.maxLength(150)]],
    body: ['', [Validators.required, Validators.maxLength(10000)]],
    buttonText: ['', Validators.maxLength(60)],
    buttonUrl: ['', Validators.maxLength(500)],
    note: ['', Validators.maxLength(500)],
  });
  private readonly values = toSignal(this.form.valueChanges.pipe(startWith(this.form.getRawValue()), debounceTime(500)));
  protected readonly ready = computed(() => {
    const v = this.values();
    return !!(v?.subject?.trim() && v?.title?.trim() && v?.body?.trim());
  });
  protected readonly preview = signal<string | null>(null);
  protected readonly previewing = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly recipientsCount = computed(() => {
    const c = this.counts.value();
    switch (this.audience()) {
      case 'Selected':
        return this.picked().size;
      case 'Supporters':
        return Number(c?.supporters ?? 0);
      case 'Blocked':
        return Number(c?.blocked ?? 0);
      default:
        return Number(c?.all ?? 0);
    }
  });
  protected readonly recipientsLabel = computed(() => `${this.recipientsCount()} чел.`);

  constructor() {
    // Предпросмотр рисует сервер — ровно тот HTML, что уйдёт людям.
    effect(() => {
      const v = this.values();
      if (!this.ready()) {
        this.preview.set(null);
        return;
      }
      this.previewing.set(true);
      this.api
        .invoke(adminPreviewMailing, { body: this.content(v) })
        .then((p) => this.preview.set(p.html))
        .catch(() => undefined)
        .finally(() => this.previewing.set(false));
    });
  }

  /** Письмо — в iframe (отдельный документ: стили письма не смешиваются со стилями сайта). */
  private readonly showPreview = effect(() => {
    const frame = this.previewFrame()?.nativeElement;
    const html = this.preview();
    if (frame && html) frame.srcdoc = html;
  });

  protected countFor(a: MailingAudience): string {
    const c = this.counts.value();
    if (a === 'Selected') return this.picked().size ? String(this.picked().size) : '';
    if (!c) return '…';
    return String(a === 'All' ? c.all : a === 'Supporters' ? c.supporters : c.blocked);
  }

  protected pick(u: AdminUserDto): void {
    this.picked.update((m) => new Map(m).set(u.id, u));
  }

  protected unpick(id: string): void {
    this.picked.update((m) => {
      const next = new Map(m);
      next.delete(id);
      return next;
    });
  }

  protected markup(kind: 'bold' | 'link' | 'list'): void {
    const area = this.bodyArea()?.nativeElement;
    if (!area) return;
    const { text, cursor } = insertMarkup(area.value, area.selectionStart, area.selectionEnd, kind);
    this.form.controls.body.setValue(text);
    setTimeout(() => {
      area.focus();
      area.setSelectionRange(cursor, cursor);
    });
  }

  protected async sendTest(): Promise<void> {
    await this.run(async () => {
      await this.api.invoke(adminSendTestMailing, { body: this.content(this.form.getRawValue()) });
      toast.success('Тестовое письмо отправлено вам на почту');
    });
  }

  protected async send(): Promise<void> {
    await this.run(async () => {
      const created = await this.api.invoke(adminCreateMailing, {
        body: {
          content: this.content(this.form.getRawValue()),
          audience: this.audience(),
          userIds: this.audience() === 'Selected' ? [...this.picked().keys()] : null,
          important: this.important(),
          onlyConfirmed: this.onlyConfirmed(),
        },
      });
      toast.success(`Рассылка запущена: ${created.total} чел.`);
      await this.router.navigate(['/admin/mailings']);
    });
  }

  private content(v: Partial<Record<keyof MailContentDto, string | null | undefined>> | undefined): MailContentDto {
    return {
      subject: v?.subject ?? '',
      title: v?.title ?? '',
      body: v?.body ?? '',
      buttonText: v?.buttonText || null,
      buttonUrl: v?.buttonUrl || null,
      note: v?.note || null,
    };
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await action();
    } catch (e) {
      this.error.set(problemMessage(e, 'Не получилось. Проверьте поля письма.'));
    } finally {
      this.busy.set(false);
    }
  }
}
