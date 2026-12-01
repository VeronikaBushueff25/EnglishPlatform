import { ChangeDetectionStrategy, Component, computed, inject, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck, lucideFlame, lucideGift, lucidePawPrint } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { Api } from '../../core/api/api';
import { getStatsSummary } from '../../core/api/fn/statistics/get-stats-summary';
import { I18n } from '../../core/i18n/i18n';
import { PetStore, QUESTS, dayChest, n, regularQuests } from '../pet/pet-store';

/** Последние 7 дней: был ли ответ и подпись дня недели. */
export function weekStrip(days: readonly { day: string; reviews: number | string }[], locale = 'ru-RU'): { label: string; active: boolean; today: boolean }[] {
  const week = days.slice(-7);
  const format = new Intl.DateTimeFormat(locale, { weekday: 'short' });
  return week.map((d, i) => {
    const [y, m, dd] = d.day.split('-').map(Number);
    return { label: format.format(new Date(y, m - 1, dd)).replace('.', ''), active: Number(d.reviews) > 0, today: i === week.length - 1 };
  });
}

/**
 * «Задания на сегодня» на главной: три просьбы питомца с прогрессом, сундук дня за все три и неделя огоньками.
 * Без питомца — приглашение завести его: задания даёт он.
 */
@Component({
  selector: 'app-daily-goals',
  imports: [RouterLink, NgIcon, HlmButtonImports],
  providers: [provideIcons({ lucideCheck, lucideFlame, lucideGift, lucidePawPrint })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    @keyframes wiggle {
      0%, 100% { transform: rotate(0); }
      25% { transform: rotate(-12deg) scale(1.1); }
      75% { transform: rotate(12deg) scale(1.1); }
    }
    .wiggle { animation: wiggle 0.6s ease-in-out 3; }
    circle { transition: stroke-dashoffset 0.8s cubic-bezier(0.2, 0.8, 0.2, 1); }
  `,
  template: `
    <section class="bg-card rounded-3xl border p-5">
      <div class="flex items-center gap-4">
        <!-- Кольцо прогресса -->
        <div class="relative size-16 shrink-0" role="img" [attr.aria-label]="'Выполнено ' + doneCount() + ' из ' + quests().length">
          <svg viewBox="0 0 64 64" class="size-16 -rotate-90">
            <circle cx="32" cy="32" r="27" fill="none" stroke-width="7" class="stroke-muted" />
            <circle cx="32" cy="32" r="27" fill="none" stroke-width="7" stroke-linecap="round" class="stroke-primary"
                    [attr.stroke-dasharray]="circumference" [attr.stroke-dashoffset]="circumference * (1 - share())" />
          </svg>
          <span class="absolute inset-0 flex items-center justify-center text-sm font-semibold tabular-nums">{{ doneCount() }}/{{ quests().length || 3 }}</span>
        </div>
        <div class="min-w-0 flex-1">
          <h2 class="text-lg font-semibold">Задания на сегодня</h2>
          <p class="text-muted-foreground text-sm">
            @if (!pet()) {
              Питомец даёт три задания в день — и сундук за все три.
            } @else if (allDone()) {
              Всё выполнено! Возвращайтесь завтра за новыми.
            } @else {
              Выполните все — и откроется сундук дня.
            }
          </p>
        </div>
        @if (chest(); as c) {
          <span class="flex size-12 shrink-0 items-center justify-center rounded-2xl text-2xl"
                [class]="c.done ? 'bg-amber-400 text-white wiggle' : 'bg-amber-500/15 text-amber-600 dark:text-amber-400'"
                [attr.title]="c.done ? 'Сундук дня открыт!' : 'Сундук дня'" [attr.aria-label]="c.done ? 'Сундук дня открыт!' : 'Сундук дня'">
            <ng-icon name="lucideGift" />
          </span>
        }
      </div>

      @if (pet()) {
        <ul class="mt-4 flex flex-col gap-2">
          @for (q of quests(); track q.kind) {
            <li class="flex items-center gap-3 rounded-2xl border px-3 py-2.5" [class.bg-success/5]="q.done" [class.border-success/30]="q.done">
              <span class="flex size-7 shrink-0 items-center justify-center rounded-full border text-xs tabular-nums"
                    [class.bg-success]="q.done" [class.text-white]="q.done" [class.border-success]="q.done">
                @if (q.done) { <ng-icon name="lucideCheck" /> } @else { {{ q.progress }}/{{ q.target }} }
              </span>
              <span class="min-w-0 flex-1 text-sm" [class.text-muted-foreground]="q.done" [class.line-through]="q.done">{{ label(q.kind) }}</span>
              @if (!q.done) {
                @if (link(q.kind); as url) {
                  <a hlmBtn size="sm" variant="outline" [routerLink]="url">{{ action(q.kind) }}</a>
                } @else {
                  <a hlmBtn size="sm" variant="outline" routerLink="/pet">{{ action(q.kind) }}</a>
                }
              } @else {
                <span class="text-muted-foreground text-xs">+{{ q.treats }} угощ.</span>
              }
            </li>
          }
        </ul>
      } @else if (pet() === null) {
        <a hlmBtn class="mt-4" routerLink="/pet"><ng-icon name="lucidePawPrint" /> Завести питомца</a>
      }

      <!-- Неделя -->
      @if (week().length > 0) {
        <div class="mt-5 flex items-center justify-between gap-2 border-t pt-4">
          <ol class="flex gap-1.5" aria-label="Последние 7 дней">
            @for (d of week(); track $index) {
              <li class="flex flex-col items-center gap-1">
                <span class="flex size-8 items-center justify-center rounded-full"
                      [class]="d.active ? 'bg-amber-500/15 text-amber-600 dark:text-amber-400' : 'bg-muted text-muted-foreground/40'"
                      [class.ring-2]="d.today" [class.ring-primary]="d.today">
                  <ng-icon name="lucideFlame" />
                </span>
                <span class="text-muted-foreground text-[11px]" translate="no">{{ d.label }}</span>
              </li>
            }
          </ol>
          <div class="text-end">
            <p class="text-2xl font-semibold tabular-nums">{{ streak() }}</p>
            <p class="text-muted-foreground text-xs">дн. подряд</p>
          </div>
        </div>
      }
    </section>
  `,
})
export class DailyGoals {
  private readonly store = inject(PetStore);
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);

  protected readonly circumference = 2 * Math.PI * 27;
  protected readonly pet = computed(() => this.store.pet());
  protected readonly quests = computed(() => (this.pet() ? regularQuests(this.pet()!) : []));
  protected readonly chest = computed(() => (this.pet() ? dayChest(this.pet()!) : undefined));
  protected readonly doneCount = computed(() => this.quests().filter((q) => q.done).length);
  protected readonly share = computed(() => (this.quests().length ? this.doneCount() / this.quests().length : 0));
  protected readonly allDone = computed(() => this.quests().length > 0 && this.doneCount() === this.quests().length);

  private readonly summary = resource({ loader: () => this.api.invoke(getStatsSummary) });
  protected readonly week = computed(() => weekStrip(this.summary.value()?.days ?? [], this.i18n.language() === 'En' ? 'en-GB' : 'ru-RU'));
  protected readonly streak = computed(() => n(this.summary.value()?.currentStreak));

  constructor() {
    // Занятие и новые слова сервер засчитывает сам — берём свежие просьбы.
    void this.store.load(true);
  }

  protected label(kind: string): string {
    return QUESTS[kind]?.request ?? kind;
  }

  protected action(kind: string): string {
    return QUESTS[kind]?.action ?? '';
  }

  protected link(kind: string): string | null {
    return QUESTS[kind]?.url ?? null;
  }
}
