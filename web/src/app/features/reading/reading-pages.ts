import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucideBookOpenText, lucideCircleCheck, lucideClipboardPaste, lucideClock, lucidePencil, lucideSave, lucideTrash2 } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { HlmTextareaImports } from '@spartan-ng/helm/textarea';
import { Api } from '../../core/api/api';
import { createOwnText } from '../../core/api/fn/reading/create-own-text';
import { deleteOwnText } from '../../core/api/fn/reading/delete-own-text';
import { getReadingText } from '../../core/api/fn/reading/get-reading-text';
import { listOwnTexts } from '../../core/api/fn/reading/list-own-texts';
import { updateOwnText } from '../../core/api/fn/reading/update-own-text';
import { getPlusLimits } from '../../core/api/fn/plus/get-plus-limits';
import { listReadingTexts } from '../../core/api/fn/reading/list-reading-texts';
import { CefrLevel } from '../../core/api/models/cefr-level';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { PlusStatus, isPlusRequired } from '../../shared/plus-status';
import { PlusUpsell } from '../../shared/plus-upsell';
import { CEFR_LEVELS } from '../dictionary/vocabulary-labels';
import { Reader } from './reader';

const OWN_TEXT_KEY = 'ep-own-text';

/** Минут чтения при ~150 словах в минуту для изучающего язык. */
export function readingMinutes(words: number): number {
  return Math.max(1, Math.round(words / 150));
}

/** Название по первым словам текста — подсказка при сохранении своего текста. */
export function titleFrom(body: string): string {
  const words = body.trim().split(/\s+/).slice(0, 6).join(' ');
  return words.length > 60 ? words.slice(0, 60).trimEnd() + '…' : words;
}

/** Библиотека текстов (/reading): по уровням; вкладка «Мои тексты» (?tab=mine) и «Свой текст». */
@Component({
  selector: 'app-reading-list',
  imports: [RouterLink, NgIcon, ErrorAlert, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideBookOpenText, lucideCircleCheck, lucideClipboardPaste, lucideClock })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <h1 class="text-2xl font-semibold tracking-tight">Чтение</h1>
        <a hlmBtn variant="outline" size="sm" routerLink="/reading/own">
          <ng-icon name="lucideClipboardPaste" />
          Свой текст
        </a>
      </div>
      <p class="text-muted-foreground -mt-2 text-sm">Читайте и нажимайте на незнакомые слова: перевод, произношение и «в мои слова» — не отрываясь от текста.</p>

      @if (plus.enabled()) {
      <div class="bg-muted flex gap-1 self-start rounded-full p-1" role="tablist" aria-label="Тексты">
        <a role="tab" routerLink="/reading" [attr.aria-selected]="!mine()" class="rounded-full px-4 py-1.5 text-sm font-medium" [class.bg-background]="!mine()" [class.shadow-sm]="!mine()">Библиотека</a>
        <a role="tab" routerLink="/reading" [queryParams]="{ tab: 'mine' }" [attr.aria-selected]="mine()" class="rounded-full px-4 py-1.5 text-sm font-medium" [class.bg-background]="mine()" [class.shadow-sm]="mine()">
          Мои тексты @if (own.value(); as o) { @if (o.length) { <span class="text-muted-foreground tabular-nums">{{ o.length }}</span> } }
        </a>
      </div>
      }

      @if (mine()) {
        <p class="text-muted-foreground text-sm">
          Свои статьи, книги и тексты песен: хранятся в аккаунте, видны с любого устройства, уровень определяется сам.
          @if (quota(); as q) {
            Бесплатно — {{ q.limit }} в месяц, сейчас {{ q.used }} из {{ q.limit }}. <a routerLink="/plus" class="text-primary hover:underline">Без ограничений — в Plus</a>.
          }
        </p>
        <a hlmBtn size="sm" routerLink="/reading/own" class="self-start"><ng-icon name="lucideClipboardPaste" /> Добавить текст</a>
        @if (own.error()) {
          <app-error-alert message="Не удалось загрузить ваши тексты." />
        }
        <ul class="flex flex-col gap-2 transition-opacity" [class.opacity-60]="own.isLoading()">
          @for (t of own.value() ?? []; track t.id) {
            <li>
              <a hlmCard [routerLink]="['/reading', t.id]" class="hover:border-primary/40 gap-2 py-4 transition-colors">
                <div class="flex items-center gap-2 px-5">
                  <span hlmBadge variant="secondary">{{ t.level }}</span>
                  @if (t.readAt) {
                    <span class="text-success ms-auto flex items-center gap-1 text-xs font-medium"><ng-icon name="lucideCircleCheck" /> Прочитан</span>
                  }
                  <span class="text-muted-foreground flex items-center gap-1 text-xs" [class.ms-auto]="!t.readAt"><ng-icon name="lucideClock" /> {{ minutes(+t.wordCount) }} мин</span>
                </div>
                <p class="px-5 text-lg font-semibold" lang="en">{{ t.title }}</p>
                <p class="text-muted-foreground line-clamp-2 px-5 text-sm" lang="en">{{ t.preview }}</p>
              </a>
            </li>
          } @empty {
            @if (!own.isLoading()) {
              <li class="text-muted-foreground py-6 text-center">Здесь появятся тексты, которые вы сохраните.</li>
            }
          }
        </ul>
      } @else {
      <div class="flex flex-wrap gap-1.5" role="group" aria-label="Уровень">
        <button hlmBtn size="sm" type="button" [variant]="level() === null ? 'default' : 'outline'" (click)="level.set(null)">Все</button>
        @for (l of levels; track l) {
          <button hlmBtn size="sm" type="button" [variant]="level() === l ? 'default' : 'outline'" (click)="level.set(l)">{{ l }}</button>
        }
      </div>

      @if (texts.error()) {
        <app-error-alert message="Не удалось загрузить тексты." />
      }
      <ul class="flex flex-col gap-2 transition-opacity" [class.opacity-60]="texts.isLoading()">
        @for (t of texts.value()?.items ?? []; track t.id) {
          <li>
            <a hlmCard [routerLink]="['/reading', t.id]" class="hover:border-primary/40 gap-2 py-4 transition-colors">
              <div class="flex items-center gap-2 px-5">
                <span hlmBadge variant="secondary">{{ t.level }}</span>
                @if (t.topic) {
                  <span class="text-muted-foreground text-xs">{{ t.topic }}</span>
                }
                @if (t.readAt) {
                  <span class="text-success ms-auto flex items-center gap-1 text-xs font-medium"><ng-icon name="lucideCircleCheck" /> Прочитан</span>
                }
                <span class="text-muted-foreground flex items-center gap-1 text-xs" [class.ms-auto]="!t.readAt"><ng-icon name="lucideClock" /> {{ minutes(+t.wordCount) }} мин</span>
              </div>
              <p class="px-5 text-lg font-semibold" lang="en">{{ t.title }}</p>
              <p class="text-muted-foreground line-clamp-2 px-5 text-sm" lang="en">{{ t.preview }}</p>
            </a>
          </li>
        } @empty {
          @if (!texts.isLoading()) {
            <li class="text-muted-foreground py-6 text-center">Текстов этого уровня пока нет.</li>
          }
        }
      </ul>
      }
    </div>
  `,
})
export class ReadingList {
  private readonly api = inject(Api);

  /** ?tab=mine — вкладка «Мои тексты». */
  readonly tab = input<string | undefined>(undefined);
  protected readonly plus = inject(PlusStatus);
  /** «Мои тексты» — часть Plus: пока Plus скрыт, вкладки нет. */
  protected readonly mine = computed(() => this.tab() === 'mine' && this.plus.enabled());
  protected readonly own = resource({
    loader: () => this.api.invoke(listOwnTexts),
  });
  protected readonly quota = signal<{ used: number; limit: number } | null>(null);

  constructor() {
    this.api.invoke(getPlusLimits).then(
      (l) => this.quota.set(l.plus ? null : { used: Number(l.texts.used), limit: Number(l.texts.limit) }),
      () => undefined,
    );
  }

  protected readonly levels = CEFR_LEVELS;
  protected readonly level = signal<CefrLevel | null>(null);
  protected readonly minutes = readingMinutes;
  protected readonly texts = resource({
    params: () => ({ level: this.level() ?? undefined, pageSize: 50 }),
    loader: ({ params }) => this.api.invoke(listReadingTexts, params),
  });
}

/** Текст из библиотеки или свой текст (/reading/:id): свой можно изменить и удалить. */
@Component({
  selector: 'app-reading-text',
  imports: [FormsModule, RouterLink, NgIcon, Reader, ErrorAlert, HlmBadgeImports, HlmButtonImports, HlmInputImports, HlmSpinnerImports, HlmTextareaImports],
  providers: [provideIcons({ lucideArrowLeft, lucidePencil, lucideTrash2, lucideSave })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      @if (text.value()?.own) {
        <a hlmBtn variant="ghost" size="sm" routerLink="/reading" [queryParams]="{ tab: 'mine' }" class="self-start">
          <ng-icon name="lucideArrowLeft" />
          Мои тексты
        </a>
      } @else {
        <a hlmBtn variant="ghost" size="sm" routerLink="/reading" class="self-start">
          <ng-icon name="lucideArrowLeft" />
          Все тексты
        </a>
      }
      @if (text.error()) {
        <app-error-alert message="Текст не найден." />
      } @else if (text.value(); as t) {
        @if (editing()) {
          <form class="flex flex-col gap-3" (submit)="$event.preventDefault(); saveEdit(t.id)">
            <input hlmInput name="title" aria-label="Название" lang="en" [ngModel]="editTitle()" (ngModelChange)="editTitle.set($event)" maxlength="160" />
            <textarea hlmTextarea name="body" rows="12" lang="en" class="text-base" aria-label="Текст" [ngModel]="editBody()" (ngModelChange)="editBody.set($event)" maxlength="20000"></textarea>
            <div class="flex flex-wrap gap-2">
              <button hlmBtn type="submit" [disabled]="busy() || !editTitle().trim() || !editBody().trim()"><ng-icon name="lucideSave" /> Сохранить</button>
              <button hlmBtn variant="ghost" type="button" (click)="editing.set(false)">Отмена</button>
            </div>
          </form>
        } @else {
          <header class="flex flex-col gap-1">
            <div class="flex items-center gap-2">
              <span hlmBadge variant="secondary">{{ t.level }}</span>
              @if (t.topic) {
                <span class="text-muted-foreground text-sm">{{ t.topic }}</span>
              }
              @if (t.own) {
                <span class="text-muted-foreground text-sm">Мой текст</span>
                <button hlmBtn variant="ghost" size="sm" type="button" class="ms-auto" (click)="startEdit(t.title, t.body)"><ng-icon name="lucidePencil" /> Изменить</button>
                <button hlmBtn variant="ghost" size="sm" type="button" class="text-destructive" [disabled]="busy()" (click)="remove(t.id)"><ng-icon name="lucideTrash2" /> Удалить</button>
              }
            </div>
            <h1 class="text-2xl font-semibold tracking-tight" lang="en">{{ t.title }}</h1>
          </header>
          <app-reader [body]="t.body" [textId]="t.id" [readAt]="t.readAt ?? null" />
        }
      } @else {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      }
    </div>
  `,
})
export class ReadingTextPage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);

  readonly id = input.required<string>();
  protected readonly text = resource({
    params: () => ({ id: this.id() }),
    loader: ({ params }) => this.api.invoke(getReadingText, params),
  });
  protected readonly editing = signal(false);
  protected readonly editTitle = signal('');
  protected readonly editBody = signal('');
  protected readonly busy = signal(false);

  protected startEdit(title: string, body: string): void {
    this.editTitle.set(title);
    this.editBody.set(body);
    this.editing.set(true);
  }

  protected async saveEdit(id: string): Promise<void> {
    this.busy.set(true);
    try {
      const saved = await this.api.invoke(updateOwnText, { id, body: { title: this.editTitle().trim(), body: this.editBody() } });
      this.text.set(saved);
      this.editing.set(false);
      toast.success('Текст сохранён');
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось сохранить текст.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async remove(id: string): Promise<void> {
    if (!confirm('Удалить этот текст? Слова, добавленные из него в словарь, останутся.')) return;
    this.busy.set(true);
    try {
      await this.api.invoke(deleteOwnText, { id });
      toast.success('Текст удалён');
      await this.router.navigate(['/reading'], { queryParams: { tab: 'mine' } });
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось удалить текст.'));
    } finally {
      this.busy.set(false);
    }
  }
}

/** Свой текст (/reading/own): вставить статью, письмо, субтитры — и читать с переводом по нажатию. */
@Component({
  selector: 'app-reading-own',
  imports: [FormsModule, RouterLink, NgIcon, Reader, PlusUpsell, HlmButtonImports, HlmInputImports, HlmTextareaImports],
  providers: [provideIcons({ lucideArrowLeft, lucideSave })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" routerLink="/reading" class="self-start">
        <ng-icon name="lucideArrowLeft" />
        Чтение
      </a>
      <h1 class="text-2xl font-semibold tracking-tight">Свой текст</h1>
      @if (reading()) {
        <div class="flex flex-wrap items-center gap-2">
          <button hlmBtn variant="outline" size="sm" type="button" (click)="reading.set(false)">Изменить текст</button>
          @if (!saving() && plus.enabled()) {
            <button hlmBtn variant="outline" size="sm" type="button" (click)="startSave()"><ng-icon name="lucideSave" /> В мои тексты</button>
          }
        </div>
        @if (saving()) {
          <form class="flex flex-col gap-2 rounded-2xl border p-3" (submit)="$event.preventDefault(); save()">
            <p class="text-muted-foreground text-sm">Текст сохранится в аккаунте: откроете его с телефона и компьютера, уровень определится сам.</p>
            <div class="flex flex-wrap gap-2">
              <input hlmInput name="title" class="min-w-0 flex-1" lang="en" aria-label="Название" maxlength="160" [ngModel]="title()" (ngModelChange)="title.set($event)" />
              <button hlmBtn type="submit" [disabled]="busy() || !title().trim()">Сохранить</button>
              <button hlmBtn variant="ghost" type="button" (click)="saving.set(false)">Отмена</button>
            </div>
          </form>
        }
        @if (upsell(); as u) {
          <app-plus-upsell [message]="u" title="Бесплатные тексты в этом месяце закончились" />
        }
        <app-reader [body]="draft()" />
      } @else {
        <p class="text-muted-foreground -mt-2 text-sm">Вставьте статью, письмо, текст песни или субтитры на английском. Текст остаётся только в этом браузере.</p>
        <textarea
          hlmTextarea
          rows="12"
          lang="en"
          class="text-base"
          aria-label="Текст на английском"
          placeholder="Paste any English text here…"
          [ngModel]="draft()"
          (ngModelChange)="draft.set($event)"
        ></textarea>
        <button hlmBtn type="button" class="h-12 w-full sm:w-auto sm:self-start" [disabled]="!canRead()" (click)="read()">Читать</button>
      }
    </div>
  `,
})
export class ReadingOwn {
  private readonly api = inject(Api);
  protected readonly plus = inject(PlusStatus);
  private readonly router = inject(Router);

  protected readonly draft = signal(load());
  protected readonly reading = signal(false);
  protected readonly canRead = computed(() => /[A-Za-z]{2,}/.test(this.draft()));
  protected readonly saving = signal(false);
  protected readonly busy = signal(false);
  protected readonly title = linkedSignal(() => titleFrom(this.draft()));
  protected readonly upsell = signal<string | null>(null);

  protected startSave(): void {
    this.upsell.set(null);
    this.saving.set(true);
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    try {
      const saved = await this.api.invoke(createOwnText, { body: { title: this.title().trim(), body: this.draft().slice(0, 20000) } });
      toast.success('Текст сохранён в «Мои тексты»');
      await this.router.navigate(['/reading', saved.id]);
    } catch (e) {
      if (isPlusRequired(e)) {
        this.saving.set(false);
        this.upsell.set(problemMessage(e));
      } else {
        toast.error(problemMessage(e, 'Не удалось сохранить текст.'));
      }
    } finally {
      this.busy.set(false);
    }
  }

  protected read(): void {
    try {
      localStorage.setItem(OWN_TEXT_KEY, this.draft().slice(0, 20000));
    } catch {
      // приватный режим — просто не запомним
    }
    this.reading.set(true);
  }
}

function load(): string {
  try {
    return localStorage.getItem(OWN_TEXT_KEY) ?? '';
  } catch {
    return '';
  }
}
