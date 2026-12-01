import { ChangeDetectionStrategy, Component, ElementRef, HostListener, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck, lucideFlame, lucideLightbulb, lucideRotateCcw, lucideSkipForward, lucideStar, lucideTrophy, lucideVolume2, lucideX } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { getPracticeWords } from '../../core/api/fn/practice/get-practice-words';
import { PracticeWordDto } from '../../core/api/models/practice-word-dto';
import { Pronunciation } from '../../shared/pronunciation';
import { reportWhenDone } from '../pet/pet-store';
import { ChoiceRound, bestScore, choiceRounds, mainTranslation, sameSpelling, shuffle, spellingMask } from './game-logic';
import { GameHeader } from './games';

const ICONS = { lucideCheck, lucideFlame, lucideLightbulb, lucideRotateCcw, lucideSkipForward, lucideStar, lucideTrophy, lucideVolume2, lucideX };
const ROUNDS = 10;

/** Звёзды за результат: 3 — почти без ошибок, 2 — больше половины, 1 — за попытку. */
export function starsFor(score: number, max: number): number {
  const share = max > 0 ? score / max : 0;
  return share >= 0.9 ? 3 : share >= 0.6 ? 2 : 1;
}

/** Итог игры: звёзды, очки, лучшая серия, рекорд — и «ещё раз». */
@Component({
  selector: 'app-game-result',
  imports: [NgIcon, HlmButtonImports, HlmCardImports],
  providers: [provideIcons(ICONS)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    @keyframes pop {
      0% { transform: scale(0) rotate(-30deg); opacity: 0; }
      70% { transform: scale(1.25) rotate(8deg); opacity: 1; }
      100% { transform: scale(1) rotate(0); }
    }
    .star { animation: pop 0.45s both; }
  `,
  template: `
    <section hlmCard class="items-center gap-3 text-center">
      <div class="flex gap-1 text-5xl" [attr.aria-label]="'Звёзд: ' + stars()">
        @for (i of [0, 1, 2]; track i) {
          <ng-icon name="lucideStar" class="star" [style.animation-delay.ms]="i * 180"
                   [class]="i < stars() ? 'fill-amber-400 text-amber-400' : 'text-muted-foreground/30'" />
        }
      </div>
      <h2 class="text-2xl font-semibold">{{ title() }}</h2>
      <p class="text-muted-foreground text-sm">
        Лучшая серия: {{ bestCombo() }} · {{ record() ? 'Новый рекорд!' : 'Рекорд: ' + best() }}
      </p>
      <button hlmBtn type="button" class="h-12" (click)="again()"><ng-icon name="lucideRotateCcw" /> Ещё раз</button>
    </section>
  `,
})
export class GameResult {
  readonly stars = input.required<number>();
  readonly title = input.required<string>();
  readonly bestCombo = input.required<number>();
  readonly best = input.required<number>();
  readonly record = input.required<boolean>();
  readonly restart = output<void>();

  protected again(): void {
    this.restart.emit();
  }
}

/** Серия верных ответов подряд — огонёк над заданием. */
@Component({
  selector: 'app-combo',
  imports: [NgIcon],
  providers: [provideIcons(ICONS)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (count() >= 2) {
      <span class="inline-flex items-center gap-1 rounded-full bg-amber-500/15 px-2.5 py-0.5 text-sm font-semibold text-amber-600 dark:text-amber-400">
        <ng-icon name="lucideFlame" /> Серия {{ count() }}
      </span>
    }
  `,
})
export class Combo {
  readonly count = input.required<number>();
}

/** «На слух»: звучит английское слово — выберите перевод из четырёх. */
@Component({
  selector: 'app-listen-game',
  imports: [NgIcon, GameHeader, GameResult, Combo, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons(ICONS)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-game-header>
        <h1 class="text-2xl font-semibold tracking-tight">На слух</h1>
        <p class="text-muted-foreground text-sm">Послушайте слово и выберите перевод. Тренирует понимание речи.</p>
      </app-game-header>

      @if (state() === 'loading') {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Готовим слова…</div>
      } @else if (state() === 'few') {
        <p class="text-muted-foreground">Нужно хотя бы 4 слова с переводом в словаре.</p>
      } @else if (state() === 'done') {
        <app-game-result [stars]="stars()" [title]="'Верно ' + score() + ' из ' + rounds().length" [bestCombo]="bestCombo()"
                         [best]="best()" [record]="record()" (restart)="start()" />
      } @else if (round(); as r) {
        <div class="flex items-center gap-3">
          <div class="bg-muted h-2 flex-1 overflow-hidden rounded-full">
            <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="(index() / rounds().length) * 100"></div>
          </div>
          <span class="text-muted-foreground text-sm tabular-nums">{{ index() + 1 }} / {{ rounds().length }}</span>
        </div>
        <div class="flex min-h-7 justify-center"><app-combo [count]="combo()" /></div>

        <section hlmCard class="items-center gap-3 py-8 text-center">
          <button hlmBtn variant="outline" type="button" class="size-20 rounded-full" aria-label="Послушать ещё раз" (click)="play()">
            <ng-icon name="lucideVolume2" class="text-3xl" />
          </button>
          @if (picked()) {
            <p class="text-2xl font-semibold" lang="en">{{ r.word.text }}</p>
          } @else {
            <p class="text-muted-foreground text-sm">Нажмите, чтобы послушать ещё раз</p>
          }
        </section>

        <div class="grid gap-2 sm:grid-cols-2">
          @for (option of r.options; track option) {
            <button type="button" translate="no"
                    class="bg-card enabled:hover:border-primary min-h-14 rounded-2xl border px-4 py-3 text-start text-base font-medium transition-colors"
                    [class.border-success]="picked() && option === r.answer"
                    [class.bg-success/10]="picked() && option === r.answer"
                    [class.border-destructive]="picked() === option && option !== r.answer"
                    [class.bg-destructive/10]="picked() === option && option !== r.answer"
                    [disabled]="!!picked()" (click)="choose(option)">
              {{ option }}
            </button>
          }
        </div>
        @if (picked()) {
          <button hlmBtn type="button" class="h-12 sm:self-end" (click)="next()"><ng-icon name="lucideSkipForward" /> Дальше</button>
        }
      }
    </div>
  `,
})
export class ListenGame {
  private readonly api = inject(Api);
  private readonly pronunciation = inject(Pronunciation);

  protected readonly state = signal<'loading' | 'few' | 'play' | 'done'>('loading');
  protected readonly rounds = signal<ChoiceRound[]>([]);
  protected readonly index = signal(0);
  protected readonly round = computed(() => this.rounds()[this.index()]);
  protected readonly picked = signal<string | null>(null);
  protected readonly score = signal(0);
  protected readonly combo = signal(0);
  protected readonly bestCombo = signal(0);
  protected readonly best = signal(0);
  protected readonly record = signal(false);
  protected readonly stars = computed(() => starsFor(this.score(), this.rounds().length));

  constructor() {
    // Питомец засчитывает сыгранную игру (просьбы дня, гирлянда в комнате).
    reportWhenDone(this.state, 'Listen');
    void this.start();
  }

  @HostListener('document:keydown', ['$event'])
  protected onKey(event: KeyboardEvent): void {
    if (this.state() !== 'play') return;
    const n = Number(event.key);
    const r = this.round();
    if (!this.picked() && r && n >= 1 && n <= r.options.length) this.choose(r.options[n - 1]);
    else if (this.picked() && event.key === 'Enter') this.next();
    else if (event.key === ' ') {
      event.preventDefault();
      this.play();
    }
  }

  protected async start(): Promise<void> {
    this.state.set('loading');
    const words = await this.api.invoke(getPracticeWords, { count: 30 });
    const rounds = choiceRounds(words, ROUNDS);
    if (rounds.length < 4 || rounds[0].options.length < 4) {
      this.state.set('few');
      return;
    }
    this.rounds.set(rounds);
    this.index.set(0);
    this.score.set(0);
    this.combo.set(0);
    this.bestCombo.set(0);
    this.picked.set(null);
    this.state.set('play');
    this.play();
  }

  protected play(): void {
    const r = this.round();
    if (r) this.pronunciation.speak(r.word.text);
  }

  protected choose(option: string): void {
    const r = this.round();
    if (!r || this.picked()) return;
    this.picked.set(option);
    if (option === r.answer) {
      this.score.update((s) => s + 1);
      this.combo.update((c) => c + 1);
      this.bestCombo.update((b) => Math.max(b, this.combo()));
      setTimeout(() => this.round() === r && this.next(), 900);
    } else {
      this.combo.set(0);
    }
  }

  protected next(): void {
    if (this.index() + 1 >= this.rounds().length) {
      const { best, record } = bestScore('ep-best-listen', this.score());
      this.best.set(best);
      this.record.set(record);
      this.state.set('done');
      return;
    }
    this.index.update((i) => i + 1);
    this.picked.set(null);
    this.play();
  }
}

/** «Напиши слово»: перевод на русском — написать по-английски. Подсказка открывает буквы, но даёт меньше очков. */
@Component({
  selector: 'app-spell-game',
  imports: [FormsModule, NgIcon, GameHeader, GameResult, Combo, HlmButtonImports, HlmCardImports, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons(ICONS)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-game-header>
        <h1 class="text-2xl font-semibold tracking-tight">Напиши слово</h1>
        <p class="text-muted-foreground text-sm">Вспомните слово сами — так оно переходит в активный словарь. Без подсказки — 2 очка, с подсказкой — 1.</p>
      </app-game-header>

      @if (state() === 'loading') {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Готовим слова…</div>
      } @else if (state() === 'few') {
        <p class="text-muted-foreground">Нужно хотя бы 4 слова с переводом в словаре.</p>
      } @else if (state() === 'done') {
        <app-game-result [stars]="stars()" [title]="'Очков: ' + score() + ' из ' + words().length * 2" [bestCombo]="bestCombo()"
                         [best]="best()" [record]="record()" (restart)="start()" />
      } @else if (word(); as w) {
        <div class="flex items-center gap-3">
          <div class="bg-muted h-2 flex-1 overflow-hidden rounded-full">
            <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="(index() / words().length) * 100"></div>
          </div>
          <span class="text-muted-foreground text-sm tabular-nums">{{ index() + 1 }} / {{ words().length }}</span>
        </div>
        <div class="flex min-h-7 justify-center"><app-combo [count]="combo()" /></div>

        <section hlmCard class="items-center gap-3 py-8 text-center"
                 [class.border-success]="status() === 'ok'" [class.border-destructive]="status() === 'bad'">
          <p translate="no" class="text-2xl font-semibold">{{ translation() }}</p>
          <p class="text-muted-foreground font-mono text-lg tracking-[0.2em]" lang="en" aria-hidden="true">{{ mask() }}</p>
          @if (status() === 'bad') {
            <p class="text-destructive text-sm">Правильно: <b lang="en">{{ w.text }}</b></p>
          } @else if (status() === 'ok') {
            <p class="text-success flex items-center gap-1 text-sm font-medium"><ng-icon name="lucideCheck" /> Верно!</p>
          }
        </section>

        <form class="flex flex-col gap-2 sm:flex-row" (ngSubmit)="submit()">
          <input #answerInput hlmInput name="answer" class="h-12 flex-1 text-lg" lang="en" autocomplete="off" autocapitalize="off" spellcheck="false"
                 aria-label="Слово по-английски" placeholder="По-английски…" [ngModel]="typed()" (ngModelChange)="typed.set($event)"
                 [readonly]="status() !== null" />
          @if (status() === null) {
            <button hlmBtn type="submit" class="h-12" [disabled]="!typed().trim()"><ng-icon name="lucideCheck" /> Проверить</button>
          } @else {
            <button hlmBtn type="submit" class="h-12"><ng-icon name="lucideSkipForward" /> Дальше</button>
          }
        </form>
        @if (status() === null) {
          <div class="flex flex-wrap gap-2">
            <button hlmBtn variant="ghost" size="sm" type="button" (click)="hint()"><ng-icon name="lucideLightbulb" /> Подсказка</button>
            <button hlmBtn variant="ghost" size="sm" type="button" (click)="giveUp()"><ng-icon name="lucideX" /> Не помню</button>
          </div>
        }
      }
    </div>
  `,
})
export class SpellGame {
  private readonly api = inject(Api);
  private readonly pronunciation = inject(Pronunciation);
  private readonly answerInput = viewChild<ElementRef<HTMLInputElement>>('answerInput');

  protected readonly state = signal<'loading' | 'few' | 'play' | 'done'>('loading');
  protected readonly words = signal<PracticeWordDto[]>([]);
  protected readonly index = signal(0);
  protected readonly word = computed(() => this.words()[this.index()]);
  protected readonly translation = computed(() => (this.word() ? mainTranslation(this.word()!) : ''));
  protected readonly typed = signal('');
  protected readonly revealed = signal(1);
  protected readonly status = signal<'ok' | 'bad' | null>(null);
  protected readonly mask = computed(() => {
    const w = this.word();
    if (!w) return '';
    return spellingMask(w.text, this.status() ? w.text.length : this.revealed());
  });
  protected readonly score = signal(0);
  protected readonly combo = signal(0);
  protected readonly bestCombo = signal(0);
  protected readonly best = signal(0);
  protected readonly record = signal(false);
  protected readonly stars = computed(() => starsFor(this.score(), this.words().length * 2));

  constructor() {
    // Питомец засчитывает сыгранную игру (просьбы дня, гирлянда в комнате).
    reportWhenDone(this.state, 'Spell');
    void this.start();
  }

  protected async start(): Promise<void> {
    this.state.set('loading');
    const words = (await this.api.invoke(getPracticeWords, { count: 30 })).filter((w) => mainTranslation(w) && w.text.trim().length <= 30);
    if (words.length < 4) {
      this.state.set('few');
      return;
    }
    this.words.set(shuffle(words).slice(0, ROUNDS));
    this.index.set(0);
    this.score.set(0);
    this.combo.set(0);
    this.bestCombo.set(0);
    this.reset();
    this.state.set('play');
  }

  protected submit(): void {
    if (this.status() !== null) {
      this.next();
      return;
    }
    const w = this.word();
    if (!w || !this.typed().trim()) return;
    const ok = sameSpelling(this.typed(), w.text);
    this.finish(ok);
  }

  /** Открывает ещё одну букву; если открыто почти всё — это уже не вспоминание, засчитываем как ошибку. */
  protected hint(): void {
    const w = this.word();
    if (!w) return;
    const letters = w.text.replace(/[^a-z]/gi, '').length;
    if (this.revealed() + 1 >= letters) {
      this.giveUp();
      return;
    }
    this.revealed.update((r) => r + 1);
    this.focus();
  }

  protected giveUp(): void {
    this.finish(false);
  }

  private finish(ok: boolean): void {
    const w = this.word()!;
    this.status.set(ok ? 'ok' : 'bad');
    this.pronunciation.speak(w.text);
    if (ok) {
      this.score.update((s) => s + (this.revealed() <= 1 ? 2 : 1));
      this.combo.update((c) => c + 1);
      this.bestCombo.update((b) => Math.max(b, this.combo()));
    } else {
      this.combo.set(0);
    }
    this.focus();
  }

  private next(): void {
    if (this.index() + 1 >= this.words().length) {
      const { best, record } = bestScore('ep-best-spell', this.score());
      this.best.set(best);
      this.record.set(record);
      this.state.set('done');
      return;
    }
    this.index.update((i) => i + 1);
    this.reset();
  }

  private reset(): void {
    this.typed.set('');
    this.revealed.set(1);
    this.status.set(null);
    this.focus();
  }

  private focus(): void {
    setTimeout(() => this.answerInput()?.nativeElement.focus());
  }
}
