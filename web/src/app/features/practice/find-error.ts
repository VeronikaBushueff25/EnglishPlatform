import { ChangeDetectionStrategy, Component, HostListener, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideBookOpen, lucideCheck, lucideLightbulb, lucideSkipForward, lucideVolume2, lucideX } from '@ng-icons/lucide';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { getFindErrorRound } from '../../core/api/fn/grammar/get-find-error-round';
import { ErrorSentenceDto } from '../../core/api/models/error-sentence-dto';
import { AuthService } from '../../core/auth/auth.service';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { Pronunciation } from '../../shared/pronunciation';
import { userKey } from '../../shared/support-status';
import { reportWhenDone } from '../pet/pet-store';
import { correctedParts, findErrorPoints } from './find-error-logic';
import { bestScore } from './game-logic';
import { GameHeader } from './games';
import { Combo, GameResult, starsFor } from './games-extra';

const LEVELS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];
const LEVEL_KEY = 'owlish-find-error-level';
const ROUNDS = 10;

interface Answer {
  item: ErrorSentenceDto;
  correct: boolean;
}

/**
 * «Найди ошибку» (/practice/find-error): в предложении одна ошибка — нажать на неправильное слово. После ответа —
 * исправление, объяснение и ссылка на правило. Уровень — по тесту (грамматика), его можно поменять.
 */
@Component({
  selector: 'app-find-error',
  imports: [RouterLink, NgIcon, GameHeader, GameResult, Combo, ErrorAlert, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideBookOpen, lucideCheck, lucideLightbulb, lucideSkipForward, lucideVolume2, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    @keyframes shake {
      25% { transform: translateX(-4px); }
      75% { transform: translateX(4px); }
    }
    .shake { animation: shake 0.25s 2; }
  `,
  template: `
    <div class="flex flex-col gap-4">
      <app-game-header>
        <h1 class="text-2xl font-semibold tracking-tight">Найди ошибку</h1>
        <p class="text-muted-foreground text-sm">В каждом предложении одна ошибка. Нажмите на неправильное слово — а потом посмотрите, как правильно и почему.</p>
      </app-game-header>

      <!-- Уровень -->
      <div class="flex flex-wrap items-center gap-1.5" role="radiogroup" aria-label="Уровень">
        <button type="button" role="radio" class="rounded-full border px-3 py-1 text-sm transition-colors"
                [attr.aria-checked]="!chosen()" [class]="!chosen() ? 'bg-primary text-primary-foreground border-primary' : 'hover:border-primary/50'"
                (click)="pickLevel('')">
          Мой уровень{{ autoLevel() ? ' · ' + autoLevel() : '' }}
        </button>
        @for (l of levels; track l) {
          <button type="button" role="radio" class="rounded-full border px-3 py-1 text-sm tabular-nums transition-colors"
                  [attr.aria-checked]="chosen() === l" [class]="chosen() === l ? 'bg-primary text-primary-foreground border-primary' : 'hover:border-primary/50'"
                  (click)="pickLevel(l)">{{ l }}</button>
        }
      </div>
      @if (!chosen() && autoLevel() && !fromTest()) {
        <p class="text-muted-foreground -mt-2 text-xs">Уровень пока не определён — начинаем с {{ autoLevel() }}. <a routerLink="/placement" class="text-primary hover:underline">Пройти тест уровня</a></p>
      }

      @if (error(); as message) {
        <app-error-alert [message]="message" />
      } @else if (state() === 'loading') {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Готовим предложения…</div>
      } @else if (state() === 'done') {
        <app-game-result [stars]="stars()" [title]="'Верно ' + correctCount() + ' из ' + items().length" [bestCombo]="bestCombo()"
                         [best]="best()" [record]="record()" (restart)="start()" />
        @if (missed().length > 0) {
          <section hlmCard class="gap-3 py-4">
            <h2 class="px-5 font-semibold">Разбор ошибок</h2>
            <ul class="flex flex-col divide-y px-5">
              @for (a of missed(); track a.item.id) {
                <li class="flex flex-col gap-1 py-3 first:pt-0 last:pb-0">
                  <p class="text-muted-foreground text-sm line-through" lang="en">{{ a.item.wrong }}</p>
                  <p class="font-medium" lang="en">{{ a.item.correct }}</p>
                  <p class="text-muted-foreground text-sm">{{ a.item.explanation }}</p>
                </li>
              }
            </ul>
          </section>
        }
      } @else if (item(); as it) {
        <div class="flex items-center gap-3">
          <div class="bg-muted h-2 flex-1 overflow-hidden rounded-full">
            <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="(index() / items().length) * 100"></div>
          </div>
          <span class="text-muted-foreground text-sm tabular-nums">{{ index() + 1 }} / {{ items().length }}</span>
        </div>
        <div class="flex min-h-7 items-center justify-center gap-2">
          <span hlmBadge variant="secondary">{{ it.level }}</span>
          <app-combo [count]="combo()" />
        </div>

        <section hlmCard class="gap-4 px-5 py-6" [class.shake]="shake()">
          <p class="flex flex-wrap justify-center gap-x-1.5 gap-y-2 text-xl leading-relaxed sm:text-2xl" lang="en">
            @for (t of it.tokens; track $index; let i = $index) {
              <button type="button"
                      class="rounded-lg px-1.5 py-0.5 transition-colors"
                      [class]="tokenClass(it, i)"
                      [disabled]="answered()"
                      (click)="pick(i)">{{ t }}</button>
            }
          </p>

          @if (!answered()) {
            <div class="flex flex-wrap items-center justify-center gap-2">
              @if (hinted()) {
                <span class="rounded-full bg-amber-500/15 px-3 py-1 text-sm text-amber-700 dark:text-amber-300">Подсказка: {{ it.category }}</span>
              } @else {
                <button hlmBtn variant="ghost" size="sm" type="button" (click)="hinted.set(true)"><ng-icon name="lucideLightbulb" /> Подсказка (−1 очко)</button>
              }
            </div>
          } @else {
            <div class="flex flex-col gap-2 rounded-2xl p-4" [class]="lastCorrect() ? 'bg-success/10' : 'bg-destructive/10'">
              <p class="flex items-center gap-1.5 font-medium" [class]="lastCorrect() ? 'text-success' : 'text-destructive'">
                <ng-icon [name]="lastCorrect() ? 'lucideCheck' : 'lucideX'" /> {{ lastCorrect() ? 'Верно! +' + lastPoints() : 'Ошибка была в другом месте' }}
              </p>
              <p class="flex flex-wrap items-center gap-x-1 text-lg" lang="en">
                @for (p of corrected(); track $index) {
                  <span [class]="p.fixed ? 'text-success font-semibold underline decoration-2 underline-offset-4' : ''">{{ p.text }}</span>
                }
                <button hlmBtn variant="ghost" size="icon" type="button" class="size-8" aria-label="Послушать" (click)="speak(it.correct)">
                  <ng-icon name="lucideVolume2" />
                </button>
              </p>
              @if (it.fix === '') {
                <p class="text-muted-foreground text-sm">Выделенное слово лишнее — его нужно убрать.</p>
              }
              <p class="text-sm">{{ it.explanation }}</p>
              <div class="flex flex-wrap items-center gap-2">
                <span hlmBadge variant="outline">{{ it.category }}</span>
                @if (it.topicSlug) {
                  <a [routerLink]="['/grammar', it.topicSlug]" target="_blank" class="text-primary inline-flex items-center gap-1 text-sm hover:underline">
                    <ng-icon name="lucideBookOpen" /> Правило
                  </a>
                }
              </div>
            </div>
            <button hlmBtn type="button" class="h-12 sm:self-end" (click)="next()"><ng-icon name="lucideSkipForward" /> Дальше</button>
          }
        </section>
      }
    </div>
  `,
})
export class FindError {
  private readonly api = inject(Api);
  private readonly pronunciation = inject(Pronunciation);
  private readonly levelKey = userKey(LEVEL_KEY, inject(AuthService).user()?.id);

  protected readonly levels = LEVELS;
  protected readonly state = signal<'loading' | 'play' | 'done'>('loading');
  protected readonly error = signal<string | null>(null);
  protected readonly chosen = signal(readLevel(this.levelKey));
  protected readonly autoLevel = signal<string | null>(null);
  protected readonly fromTest = signal(false);

  protected readonly items = signal<ErrorSentenceDto[]>([]);
  protected readonly index = signal(0);
  protected readonly item = computed(() => this.items()[this.index()]);
  protected readonly picked = signal<number | null>(null);
  protected readonly answered = computed(() => this.picked() !== null);
  protected readonly hinted = signal(false);
  protected readonly shake = signal(false);
  protected readonly answers = signal<Answer[]>([]);
  protected readonly score = signal(0);
  protected readonly combo = signal(0);
  protected readonly bestCombo = signal(0);
  protected readonly best = signal(0);
  protected readonly record = signal(false);
  protected readonly lastPoints = signal(0);

  protected readonly lastCorrect = computed(() => this.answers().at(-1)?.correct ?? false);
  protected readonly correctCount = computed(() => this.answers().filter((a) => a.correct).length);
  protected readonly missed = computed(() => this.answers().filter((a) => !a.correct));
  protected readonly stars = computed(() => starsFor(this.score(), this.items().length * 2));
  protected readonly corrected = computed(() => {
    const it = this.item();
    return it ? correctedParts(it.tokens, { start: +it.errorStart, length: +it.errorLength, fix: it.fix }) : [];
  });

  constructor() {
    // Питомец засчитывает сыгранную игру (просьбы дня, гирлянда в комнате).
    reportWhenDone(this.state, 'FindError');
    void this.start();
  }

  @HostListener('document:keydown', ['$event'])
  protected onKey(event: KeyboardEvent): void {
    if (this.state() === 'play' && this.answered() && event.key === 'Enter') {
      event.preventDefault();
      this.next();
    }
  }

  protected async start(): Promise<void> {
    this.state.set('loading');
    this.error.set(null);
    try {
      const round = await this.api.invoke(getFindErrorRound, { count: ROUNDS, level: this.chosen() || undefined });
      if (!this.chosen()) {
        this.autoLevel.set(round.level);
        this.fromTest.set(round.levelFromTest);
      }
      this.items.set(round.items);
      this.index.set(0);
      this.answers.set([]);
      this.score.set(0);
      this.combo.set(0);
      this.bestCombo.set(0);
      this.reset();
      this.state.set(round.items.length > 0 ? 'play' : 'done');
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось загрузить предложения.'));
    }
  }

  protected pickLevel(level: string): void {
    if (level === this.chosen()) return;
    this.chosen.set(level);
    try {
      localStorage.setItem(this.levelKey, level);
    } catch {
      // без localStorage уровень просто не запомнится
    }
    void this.start();
  }

  protected pick(i: number): void {
    const it = this.item();
    if (!it || this.answered()) return;
    const start = +it.errorStart;
    const correct = i >= start && i < start + +it.errorLength;
    this.picked.set(i);
    const points = findErrorPoints(correct, this.hinted());
    this.lastPoints.set(points);
    this.score.update((s) => s + points);
    this.answers.update((a) => [...a, { item: it, correct }]);
    if (correct) {
      this.combo.update((c) => c + 1);
      this.bestCombo.update((b) => Math.max(b, this.combo()));
    } else {
      this.combo.set(0);
      this.shake.set(true);
      setTimeout(() => this.shake.set(false), 500);
    }
  }

  protected next(): void {
    if (this.index() + 1 >= this.items().length) {
      const { best, record } = bestScore('ep-best-find-error', this.score());
      this.best.set(best);
      this.record.set(record);
      this.state.set('done');
      return;
    }
    this.index.update((i) => i + 1);
    this.reset();
  }

  protected speak(text: string): void {
    this.pronunciation.speak(text);
  }

  /** До ответа — нейтральные кнопки; после — ошибка зелёным (нашли) или жёлтым (пропустили), неверный выбор — красным. */
  protected tokenClass(it: ErrorSentenceDto, i: number): string {
    const picked = this.picked();
    if (picked === null) return 'hover:bg-primary/10 hover:text-primary cursor-pointer';
    const start = +it.errorStart;
    const inError = i >= start && i < start + +it.errorLength;
    if (inError) return this.lastCorrect() ? 'bg-success/15 text-success font-semibold' : 'bg-amber-400/20 text-amber-700 dark:text-amber-300 font-semibold';
    if (i === picked) return 'bg-destructive/15 text-destructive line-through';
    return 'text-muted-foreground';
  }

  private reset(): void {
    this.picked.set(null);
    this.hinted.set(false);
  }
}

function readLevel(key: string): string {
  try {
    const value = localStorage.getItem(key) ?? '';
    return LEVELS.includes(value) ? value : '';
  } catch {
    return '';
  }
}
