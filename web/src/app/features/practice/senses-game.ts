import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, HostListener, computed, inject, signal } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideSkipForward } from '@ng-icons/lucide';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { getSensePractice } from '../../core/api/fn/practice/get-sense-practice';
import { SenseRoundDto } from '../../core/api/models/sense-round-dto';
import { SpeakButton } from '../../shared/pronunciation';
import { reportWhenDone } from '../pet/pet-store';
import { Combo, GameResult, starsFor } from './games-extra';
import { GameHeader } from './games';
import { bestScore } from './game-logic';

/** Предложение, разбитое на «до слова», слово и «после» — чтобы выделить слово. */
export function splitAround(sentence: string, word: string | null | undefined): [string, string, string] {
  const at = word ? sentence.indexOf(word) : -1;
  return at < 0 || !word ? [sentence, '', ''] : [sentence.slice(0, at), word, sentence.slice(at + word.length)];
}

/**
 * «Многозначные слова»: что значит слово в этом предложении (варианты — его же значения) и в каком предложении
 * слово употреблено в нужном значении. Расписание повторений не меняется — как в остальных играх.
 */
@Component({
  selector: 'app-senses-game',
  imports: [NgIcon, GameHeader, GameResult, Combo, SpeakButton, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideSkipForward })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-game-header>
        <h1 class="text-2xl font-semibold tracking-tight">Многозначные слова</h1>
        <p class="text-muted-foreground text-sm">У get, run, fair десятки значений. Угадайте, какое из них в предложении — и наоборот.</p>
      </app-game-header>

      @if (state() === 'loading') {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Готовим предложения…</div>
      } @else if (state() === 'few') {
        <p class="text-muted-foreground">Многозначных слов с примерами пока мало. Загляните позже — база пополняется, когда слова открывают в текстах.</p>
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

        <section hlmCard class="items-center gap-2 px-4 py-6 text-center">
          @if (r.kind === 'Meaning') {
            <p class="text-muted-foreground text-sm">Что значит <b class="text-foreground" lang="en">{{ r.word }}</b> в этом предложении?</p>
            <div class="flex items-start justify-center gap-1">
              <p class="text-xl leading-relaxed" lang="en">{{ parts()[0] }}<mark class="bg-primary/15 text-foreground rounded px-1 font-semibold">{{ parts()[1] }}</mark>{{ parts()[2] }}</p>
              <app-speak-button [text]="r.sentence ?? ''" />
            </div>
            @if (picked() !== null && r.translation) {
              <p translate="no" class="text-muted-foreground text-sm">{{ r.translation }}</p>
            }
          } @else {
            <p class="text-muted-foreground text-sm">В каком предложении <b class="text-foreground" lang="en">{{ r.word }}</b> значит</p>
            <p translate="no" class="text-2xl font-semibold">«{{ r.meaning }}»?</p>
          }
        </section>

        <div class="grid gap-2" [class.sm:grid-cols-2]="r.kind === 'Meaning'">
          @for (option of r.options; track $index; let i = $index) {
            <button type="button"
                    class="bg-card enabled:hover:border-primary min-h-14 rounded-2xl border px-4 py-3 text-start text-base transition-colors"
                    [attr.lang]="r.kind === 'Sentence' ? 'en' : null" [attr.translate]="r.kind === 'Meaning' ? 'no' : null"
                    [class.font-medium]="r.kind === 'Meaning'"
                    [class.border-success]="picked() !== null && i === r.correct"
                    [class.bg-success/10]="picked() !== null && i === r.correct"
                    [class.border-destructive]="picked() === i && i !== r.correct"
                    [class.bg-destructive/10]="picked() === i && i !== r.correct"
                    [disabled]="picked() !== null" (click)="choose(i)">
              <span class="text-muted-foreground me-2 tabular-nums">{{ i + 1 }}</span>{{ option }}
              @if (picked() !== null && r.notes[i]) {
                <span translate="no" class="text-muted-foreground block text-sm">{{ r.notes[i] }}</span>
              }
            </button>
          }
        </div>
        @if (picked() !== null) {
          <button hlmBtn type="button" class="h-12 sm:self-end" (click)="next()"><ng-icon name="lucideSkipForward" /> Дальше</button>
        }
      }
    </div>
  `,
})
export class SensesGame {
  private readonly api = inject(Api);

  protected readonly state = signal<'loading' | 'few' | 'play' | 'done'>('loading');
  protected readonly rounds = signal<SenseRoundDto[]>([]);
  protected readonly index = signal(0);
  protected readonly round = computed(() => this.rounds()[this.index()]);
  protected readonly parts = computed(() => splitAround(this.round()?.sentence ?? '', this.round()?.highlight));
  protected readonly picked = signal<number | null>(null);
  protected readonly score = signal(0);
  protected readonly combo = signal(0);
  protected readonly bestCombo = signal(0);
  protected readonly best = signal(0);
  protected readonly record = signal(false);
  protected readonly stars = computed(() => starsFor(this.score(), this.rounds().length));

  constructor() {
    reportWhenDone(this.state, 'Senses');
    void this.start();
  }

  @HostListener('document:keydown', ['$event'])
  protected onKey(event: KeyboardEvent): void {
    if (this.state() !== 'play') return;
    const n = Number(event.key);
    const r = this.round();
    if (this.picked() === null && r && n >= 1 && n <= r.options.length) this.choose(n - 1);
    else if (this.picked() !== null && event.key === 'Enter') this.next();
  }

  protected async start(): Promise<void> {
    this.state.set('loading');
    try {
      const rounds = await this.api.invoke(getSensePractice, { count: 10 });
      if (rounds.length < 3) {
        this.state.set('few');
        return;
      }
      this.rounds.set(rounds);
    } catch (e) {
      if (e instanceof HttpErrorResponse && e.status === 409) {
        this.state.set('few');
        return;
      }
      throw e;
    }
    this.index.set(0);
    this.score.set(0);
    this.combo.set(0);
    this.bestCombo.set(0);
    this.picked.set(null);
    this.state.set('play');
  }

  protected choose(option: number): void {
    const r = this.round();
    if (!r || this.picked() !== null) return;
    this.picked.set(option);
    if (option === Number(r.correct)) {
      this.score.update((s) => s + 1);
      this.combo.update((c) => c + 1);
      this.bestCombo.update((b) => Math.max(b, this.combo()));
    } else {
      this.combo.set(0);
    }
  }

  protected next(): void {
    if (this.index() + 1 >= this.rounds().length) {
      const { best, record } = bestScore('ep-best-senses', this.score());
      this.best.set(best);
      this.record.set(record);
      this.state.set('done');
      return;
    }
    this.index.update((i) => i + 1);
    this.picked.set(null);
  }
}
