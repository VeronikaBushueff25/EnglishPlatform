import { ChangeDetectionStrategy, Component, computed, inject, input, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideFlag, lucideRocket, lucideTrendingUp } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { Api } from '../../core/api/api';
import { getStatsSummary } from '../../core/api/fn/statistics/get-stats-summary';
import { getLearningPlan } from '../../core/api/fn/placement/get-learning-plan';
import { Cefr } from '../../core/api/models/cefr';
import { DayStatDto } from '../../core/api/models/day-stat-dto';
import { I18n } from '../../core/i18n/i18n';
import { pluralRu } from '../learn/learn-format';
import { CEFR_LABELS } from '../placement/placement-labels';

export type Level = NonNullable<Cefr>;
export const LEVELS: Level[] = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];

/**
 * Примерный словарный запас, с которым обычно выходят на уровень. Ориентир, а не норматив: уровень — это ещё
 * грамматика, чтение и речь, но словарь растёт вместе с ними и хорошо показывает движение.
 */
export const LEVEL_WORDS: Record<Level, number> = { A1: 500, A2: 1000, B1: 2000, B2: 4000, C1: 8000, C2: 16000 };

/** Сколько последних дней берём для темпа. */
export const PACE_DAYS = 14;

export interface Forecast {
  /** Уровень сейчас (по тесту) или null — до A1. */
  current: Level | null;
  /** Следующая ступень; null — C2 уже позади. */
  next: Level | null;
  /** Оценка словаря: запас уровня по тесту + выученное в Owlish. */
  known: number;
  /** Доля пути от текущей ступени до следующей, 0–1. */
  progress: number;
  /** Сколько слов осталось до следующей ступени. */
  remaining: number;
  /** Новых слов в день за последние две недели. */
  pace: number;
  /** Когда при таком темпе будет следующая ступень; null — темпа пока нет. */
  eta: Date | null;
  /** «А если быстрее»: темп и дата. */
  faster: { pace: number; eta: Date } | null;
}

function addDays(date: Date, days: number): Date {
  const d = new Date(date);
  d.setDate(d.getDate() + days);
  return d;
}

/**
 * Прогноз: где вы на пути A1 → C2 и когда при нынешнем темпе будет следующая ступень.
 * <c>learned</c> — слова, которые вы узнаёте или используете; <c>days</c> — дни с числом новых слов;
 * <c>planned</c> — сколько новых слов в день стоит в вашей программе (для «а если быстрее»).
 */
export function forecast(current: Level | null, learned: number, days: readonly Pick<DayStatDto, 'newWords'>[], planned: number, today = new Date()): Forecast {
  const known = (current ? LEVEL_WORDS[current] : 0) + Math.max(0, learned);
  const reached = LEVELS.filter((l) => LEVEL_WORDS[l] <= known).at(-1) ?? null;
  const level = current && (!reached || LEVELS.indexOf(current) > LEVELS.indexOf(reached)) ? current : reached;
  const next = LEVELS[level ? LEVELS.indexOf(level) + 1 : 0] ?? null;

  const recent = days.slice(-PACE_DAYS);
  const total = recent.reduce((sum, d) => sum + Number(d.newWords ?? 0), 0);
  const pace = recent.length > 0 ? Math.round((total / PACE_DAYS) * 10) / 10 : 0;

  if (!next) {
    return { current: level, next: null, known, progress: 1, remaining: 0, pace, eta: null, faster: null };
  }

  const from = level ? LEVEL_WORDS[level] : 0;
  const to = LEVEL_WORDS[next];
  const remaining = Math.max(0, to - known);
  const progress = Math.min(1, Math.max(0, (known - from) / (to - from)));
  const eta = pace > 0 ? addDays(today, Math.ceil(remaining / pace)) : null;
  const fasterPace = Math.max(Math.ceil(pace) + 5, planned > pace ? planned : 0, 10);
  const faster = remaining > 0 ? { pace: fasterPace, eta: addDays(today, Math.ceil(remaining / fasterPace)) } : null;
  return { current: level, next, known, progress, remaining, pace, eta, faster };
}

/**
 * «Путь к следующему уровню»: ступени A1–C2, полоса до следующей и дата при вашем темпе — и при чуть большем.
 * Сам загружает программу и статистику, поэтому ставится куда угодно: на главную и в статистику.
 */
@Component({
  selector: 'app-level-forecast',
  imports: [RouterLink, NgIcon, HlmButtonImports],
  providers: [provideIcons({ lucideFlag, lucideRocket, lucideTrendingUp })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    @keyframes grow {
      from { transform: scaleX(0); }
    }
    .grow { transform-origin: left; animation: grow 1s cubic-bezier(0.2, 0.8, 0.2, 1) both; }
  `,
  template: `
    @if (data(); as f) {
      <section class="relative overflow-hidden rounded-3xl border bg-gradient-to-br from-violet-500/10 via-sky-500/10 to-emerald-500/10 p-5">
        <!-- Ступени -->
        <ol class="mb-4 flex items-center gap-1" aria-label="Уровни A1–C2">
          @for (l of levels; track l; let last = $last) {
            <li class="flex flex-1 items-center gap-1 last:flex-none">
              <span class="flex size-9 shrink-0 items-center justify-center rounded-full text-xs font-semibold transition-colors"
                    [class]="stepClass(l, f)">{{ l }}</span>
              @if (!last) {
                <span class="h-1 flex-1 rounded-full" [class]="lineClass(l, f)"></span>
              }
            </li>
          }
        </ol>

        @if (f.next) {
          <p class="text-muted-foreground flex items-center gap-1.5 text-sm"><ng-icon name="lucideFlag" /> Цель — {{ f.next }} · {{ levelLabel(f.next) }}</p>
          @if (f.eta) {
            <h2 class="mt-1 text-2xl font-semibold tracking-tight text-balance">Уровень {{ f.next }} — к {{ date(f.eta) }}</h2>
            <p class="text-muted-foreground mt-1 text-sm">Ваш темп — {{ paceLabel(f.pace) }} в день за последние две недели.</p>
          } @else {
            <h2 class="mt-1 text-xl font-semibold tracking-tight text-balance">Начните учить новые слова — и мы посчитаем, когда вы достигнете {{ f.next }}.</h2>
          }

          <div class="mt-4">
            <div class="flex items-baseline justify-between text-sm">
              <span class="font-medium tabular-nums">{{ percent(f.progress) }}%</span>
              <span class="text-muted-foreground">Ещё {{ wordsLabel(f.remaining) }} до уровня {{ f.next }}.</span>
            </div>
            <div class="bg-background/70 mt-1.5 h-3 overflow-hidden rounded-full">
              <div class="grow h-full rounded-full bg-gradient-to-r from-violet-500 to-sky-500" [style.width.%]="percent(f.progress)"></div>
            </div>
          </div>

          @if (f.faster && (!f.eta || f.faster.eta < f.eta)) {
            <p class="bg-background/70 mt-4 flex items-start gap-2 rounded-2xl p-3 text-sm">
              <ng-icon name="lucideRocket" class="text-primary mt-0.5 shrink-0" />
              <span>Если учить по {{ f.faster.pace }} новых слов в день — к {{ date(f.faster.eta) }}.</span>
            </p>
          }
        } @else {
          <h2 class="text-2xl font-semibold tracking-tight">Вы на вершине: C2!</h2>
          <p class="text-muted-foreground mt-1 text-sm">Дальше — читать, слушать и говорить. Словарь продолжит расти.</p>
        }

        <div class="mt-4 flex flex-wrap items-center gap-2">
          @if (!f.current && !hasPlacement()) {
            <a hlmBtn size="sm" routerLink="/placement"><ng-icon name="lucideTrendingUp" /> Пройти тест уровня</a>
            <span class="text-muted-foreground text-xs">Пройдите тест уровня — прогноз станет точнее.</span>
          } @else if (compact()) {
            <a hlmBtn size="sm" variant="ghost" routerLink="/stats">Подробнее</a>
          }
        </div>
        @if (!compact()) {
          <p class="text-muted-foreground mt-3 text-xs">
            Прогноз по словарному запасу: уровень по тесту плюс слова, которые вы в Owlish узнаёте и используете. Ориентир, а не экзамен.
          </p>
        }
      </section>
    }
  `,
})
export class LevelForecast {
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);

  /** Короткий вид для главной: без пояснения, со ссылкой на статистику. */
  readonly compact = input(false);

  private readonly plan = resource({ loader: () => this.api.invoke(getLearningPlan) });
  private readonly summary = resource({ loader: () => this.api.invoke(getStatsSummary) });

  protected readonly levels = LEVELS;
  protected readonly hasPlacement = computed(() => !!this.plan.value()?.hasPlacement);
  protected readonly data = computed<Forecast | null>(() => {
    const plan = this.plan.value();
    const s = this.summary.value();
    if (!plan || !s) return null;
    return forecast(plan.overall ?? null, Number(s.passive) + Number(s.active), s.days, Number(plan.dailyNewWords));
  });

  protected stepClass(l: Level, f: Forecast): string {
    const i = LEVELS.indexOf(l);
    const reached = f.current ? LEVELS.indexOf(f.current) : -1;
    if (i <= reached) return 'bg-primary text-primary-foreground';
    if (l === f.next) return 'bg-background text-primary ring-2 ring-primary';
    return 'bg-background/70 text-muted-foreground';
  }

  protected lineClass(l: Level, f: Forecast): string {
    const reached = f.current ? LEVELS.indexOf(f.current) : -1;
    return LEVELS.indexOf(l) < reached ? 'bg-primary' : 'bg-background/70';
  }

  protected levelLabel(l: Level): string {
    return CEFR_LABELS[l];
  }

  protected percent(share: number): number {
    return Math.round(share * 100);
  }

  protected wordsLabel(n: number): string {
    return `${n} ${pluralRu(n, 'слово', 'слова', 'слов')}`;
  }

  protected paceLabel(pace: number): string {
    const rounded = pace >= 10 ? Math.round(pace) : Math.round(pace * 10) / 10;
    // Дробное число — «2,5 слова»: в русском после дроби родительный падеж единственного числа.
    return Number.isInteger(rounded) ? this.wordsLabel(rounded) : `${String(rounded).replace('.', this.i18n.language() === 'En' ? '.' : ',')} слова`;
  }

  protected date(d: Date): string {
    const locale = this.i18n.language() === 'En' ? 'en-GB' : 'ru-RU';
    return new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', year: 'numeric' }).format(d);
  }
}
