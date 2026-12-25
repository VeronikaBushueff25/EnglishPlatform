import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, output, resource, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { adminCancelPlus } from '../../../core/api/fn/admin-plus/admin-cancel-plus';
import { adminGetUserPlus } from '../../../core/api/fn/admin-plus/admin-get-user-plus';
import { adminGrantPlus } from '../../../core/api/fn/admin-plus/admin-grant-plus';
import { AdminPlusDto } from '../../../core/api/models/admin-plus-dto';
import { PlusGrantDto } from '../../../core/api/models/plus-grant-dto';
import { problemMessage } from '../../../core/http/problem';

/** Plus пользователя в админке: включить или продлить после оплаты, отменить, история. */
@Component({
  selector: 'app-admin-user-plus',
  imports: [DatePipe, FormsModule, HlmButtonImports, HlmInputImports, HlmSpinnerImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-3 border-t p-4">
      @if (plus.isLoading() && !plus.hasValue()) {
        <div class="text-muted-foreground flex items-center gap-2 text-sm"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      } @else if (plus.hasValue()) {
        @let p = plus.value();
        <p class="text-sm">
          @if (p.active) {
            <span class="font-medium text-violet-700 dark:text-violet-300">✦ Plus до {{ p.until | date: 'dd.MM.yyyy HH:mm' }}</span>
          } @else {
            <span class="text-muted-foreground">Plus нет</span>
          }
        </p>

        <form class="flex flex-wrap items-end gap-2" (submit)="$event.preventDefault(); grant()">
          <div class="flex gap-1" role="group" aria-label="Срок">
            @for (m of [1, 3, 12]; track m) {
              <button hlmBtn size="sm" type="button" [variant]="months() === m && days() === 0 ? 'default' : 'outline'" (click)="months.set(m); days.set(0)">{{ m }} мес.</button>
            }
          </div>
          <label class="flex flex-col gap-1 text-xs">
            <span class="text-muted-foreground">или дней</span>
            <input hlmInput type="number" min="0" max="366" class="h-9 w-20" name="days" [ngModel]="days()" (ngModelChange)="days.set(+$event || 0); months.set(+$event ? 0 : months())" />
          </label>
          <label class="flex min-w-40 flex-1 flex-col gap-1 text-xs">
            <span class="text-muted-foreground">Пометка (где и сколько оплатил)</span>
            <input hlmInput class="h-9" name="note" maxlength="200" placeholder="Boosty, 299 ₽" [ngModel]="note()" (ngModelChange)="note.set($event)" />
          </label>
          <button hlmBtn size="sm" type="submit" class="h-9" [disabled]="busy() || (months() === 0 && days() === 0)">{{ p.active ? 'Продлить' : 'Включить Plus' }}</button>
          @if (p.active) {
            <button hlmBtn size="sm" variant="ghost" type="button" class="text-destructive h-9" [disabled]="busy()" (click)="cancel()">Отменить Plus</button>
          }
        </form>

        @if (p.history.length) {
          <details class="text-sm">
            <summary class="text-muted-foreground cursor-pointer">История ({{ p.history.length }})</summary>
            <ul class="mt-2 flex flex-col gap-1">
              @for (g of p.history; track g.id) {
                <li class="text-muted-foreground"><span class="tabular-nums">{{ g.createdAt | date: 'dd.MM.yyyy' }}</span> · {{ describe(g) }}@if (g.note) { · {{ g.note }} }</li>
              }
            </ul>
          </details>
        }
      } @else if (plus.error()) {
        <p class="text-destructive text-sm">Не удалось загрузить Plus.</p>
      }
    </div>
  `,
})
export class AdminUserPlus {
  private readonly api = inject(Api);

  readonly userId = input.required<string>();
  /** До какого момента теперь действует Plus (null — нет) — чтобы обновить строку в списке. */
  readonly changed = output<string | null>();

  protected readonly months = signal(1);
  protected readonly days = signal(0);
  protected readonly note = signal('');
  protected readonly busy = signal(false);
  protected readonly plus = resource({
    params: () => ({ userId: this.userId() }),
    loader: ({ params }) => this.api.invoke(adminGetUserPlus, params),
  });

  protected describe(g: PlusGrantDto): string {
    if (g.source === 'Cancel') return 'отменён';
    const term = [g.months ? `${g.months} мес.` : '', g.days ? `${g.days} дн.` : ''].filter(Boolean).join(' ');
    return g.source === 'Promo' ? `промокод ${g.promoCode ?? ''} · ${term}` : `включён на ${term}`;
  }

  protected async grant(): Promise<void> {
    await this.run(() => this.api.invoke(adminGrantPlus, { userId: this.userId(), body: { months: this.months(), days: this.days(), note: this.note().trim() || null } }), 'Plus включён');
    this.note.set('');
  }

  protected cancel(): Promise<void> {
    if (!confirm('Отменить Plus? Деньги, если нужно, вернуть придётся вручную.')) return Promise.resolve();
    return this.run(() => this.api.invoke(adminCancelPlus, { userId: this.userId(), body: { note: null } }), 'Plus отменён');
  }

  private async run(action: () => Promise<AdminPlusDto>, done: string): Promise<void> {
    this.busy.set(true);
    try {
      const result = await action();
      this.plus.set(result);
      this.changed.emit(result.active ? (result.until ?? null) : null);
      toast.success(done);
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    } finally {
      this.busy.set(false);
    }
  }
}
