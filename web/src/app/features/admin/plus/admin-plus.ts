import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, resource, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { adminCreatePromoCode } from '../../../core/api/fn/admin-plus/admin-create-promo-code';
import { adminListPromoCodes } from '../../../core/api/fn/admin-plus/admin-list-promo-codes';
import { adminSetPromoActive } from '../../../core/api/fn/admin-plus/admin-set-promo-active';
import { PromoCodeDto } from '../../../core/api/models/promo-code-dto';
import { problemMessage } from '../../../core/http/problem';
import { ErrorAlert } from '../../../shared/error-alert';
import { AdminNav } from '../admin-nav';

/** Plus в админке: как включать после оплаты и промокоды. */
@Component({
  selector: 'app-admin-plus',
  imports: [DatePipe, FormsModule, RouterLink, AdminNav, ErrorAlert, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmInputImports, HlmSpinnerImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-admin-nav />
      <h1 class="text-2xl font-semibold tracking-tight">Plus</h1>

      <section class="text-muted-foreground rounded-3xl border p-4 text-sm">
        <p class="text-foreground font-medium">Как включить Plus после оплаты</p>
        <p class="mt-1">
          Человек платит по ссылке со страницы <a routerLink="/plus" class="text-primary hover:underline">/plus</a> и пишет в комментарии почту.
          Найдите его в <a routerLink="/admin/users" [queryParams]="{}" class="text-primary hover:underline">«Пользователях»</a>, нажмите «✦ Plus» и выберите срок —
          дни добавятся к концу текущей подписки. Ссылка на оплату, цены и контакт — в настройках сервера, раздел <code>Plus</code>.
        </p>
      </section>

      <section hlmCard class="gap-3 py-4">
        <div class="px-4"><h2 class="font-semibold">Новый промокод</h2></div>
        <form class="flex flex-wrap items-end gap-2 px-4" (submit)="$event.preventDefault(); create()">
          <label class="flex min-w-36 flex-1 flex-col gap-1 text-xs">
            <span class="text-muted-foreground">Код (пусто — придумаем)</span>
            <input hlmInput class="h-9 not-placeholder-shown:uppercase" name="code" maxlength="32" autocomplete="off" [ngModel]="code()" (ngModelChange)="code.set($event)" />
          </label>
          <label class="flex flex-col gap-1 text-xs">
            <span class="text-muted-foreground">Дней Plus</span>
            <input hlmInput type="number" min="1" max="366" class="h-9 w-24" name="days" [ngModel]="days()" (ngModelChange)="days.set(+$event)" />
          </label>
          <label class="flex flex-col gap-1 text-xs">
            <span class="text-muted-foreground">Сколько человек</span>
            <input hlmInput type="number" min="1" max="100000" class="h-9 w-28" name="uses" [ngModel]="maxUses()" (ngModelChange)="maxUses.set(+$event)" />
          </label>
          <label class="flex flex-col gap-1 text-xs">
            <span class="text-muted-foreground">Действует до</span>
            <input hlmInput type="date" class="h-9" name="expires" [ngModel]="expires()" (ngModelChange)="expires.set($event)" />
          </label>
          <label class="flex min-w-40 flex-1 flex-col gap-1 text-xs">
            <span class="text-muted-foreground">Пометка</span>
            <input hlmInput class="h-9" name="note" maxlength="200" placeholder="Для подписчиков Boosty" [ngModel]="note()" (ngModelChange)="note.set($event)" />
          </label>
          <button hlmBtn size="sm" type="submit" class="h-9" [disabled]="busy() || !(days() >= 1) || !(maxUses() >= 1)">Создать</button>
        </form>
      </section>

      @if (codes.error()) {
        <app-error-alert message="Не удалось загрузить промокоды." />
      }
      <ul class="flex flex-col gap-2">
        @for (c of codes.value() ?? []; track c.id) {
          <li hlmCard class="flex-row flex-wrap items-center gap-3 px-4 py-3" [class.opacity-60]="!c.isActive">
            <button type="button" class="font-mono text-lg font-semibold tracking-wider" title="Скопировать" (click)="copy(c.code)">{{ c.code }}</button>
            <span class="text-muted-foreground text-sm">{{ c.days }} дн. · использован {{ c.uses }} из {{ c.maxUses }}@if (c.expiresAt) { · до {{ c.expiresAt | date: 'dd.MM.yyyy' }} }@if (c.note) { · {{ c.note }} }</span>
            @if (!c.isActive) {
              <span hlmBadge variant="outline">выключен</span>
            }
            <button hlmBtn variant="ghost" size="sm" type="button" class="ms-auto" (click)="toggle(c)">{{ c.isActive ? 'Выключить' : 'Включить' }}</button>
          </li>
        } @empty {
          @if (codes.isLoading()) {
            <li class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</li>
          } @else {
            <li class="text-muted-foreground py-6 text-center">Промокодов пока нет.</li>
          }
        }
      </ul>
    </div>
  `,
})
export class AdminPlus {
  private readonly api = inject(Api);

  protected readonly code = signal('');
  protected readonly days = signal(30);
  protected readonly maxUses = signal(1);
  protected readonly expires = signal('');
  protected readonly note = signal('');
  protected readonly busy = signal(false);
  protected readonly codes = resource({ loader: () => this.api.invoke(adminListPromoCodes) });

  protected async create(): Promise<void> {
    this.busy.set(true);
    try {
      // «До 31.12» — до конца этого дня по времени пользователя.
      const expiresAt = this.expires() ? new Date(`${this.expires()}T23:59:59`).toISOString() : null;
      const created = await this.api.invoke(adminCreatePromoCode, {
        body: { code: this.code().trim() || null, days: this.days(), maxUses: this.maxUses(), expiresAt, note: this.note().trim() || null },
      });
      this.codes.update((list) => [created, ...(list ?? [])]);
      this.code.set('');
      this.note.set('');
      toast.success(`Промокод ${created.code} создан`);
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось создать промокод.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async toggle(c: PromoCodeDto): Promise<void> {
    try {
      const updated = await this.api.invoke(adminSetPromoActive, { id: c.id, body: { active: !c.isActive } });
      this.codes.update((list) => (list ?? []).map((x) => (x.id === c.id ? updated : x)));
    } catch (e) {
      toast.error(problemMessage(e));
    }
  }

  protected async copy(code: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(code);
      toast.success('Код скопирован');
    } catch {
      // нет доступа к буферу
    }
  }
}
