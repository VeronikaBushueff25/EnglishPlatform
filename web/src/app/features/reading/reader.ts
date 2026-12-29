import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck, lucideChevronsLeft, lucideChevronsRight, lucidePause, lucideTextSelect, lucideVolume2, lucideX } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { Api } from '../../core/api/api';
import { listMyWordTexts } from '../../core/api/fn/my-words/list-my-word-texts';
import { markReadingTextRead } from '../../core/api/fn/reading/mark-reading-text-read';
import { problemMessage } from '../../core/http/problem';
import { PlusStatus } from '../../shared/plus-status';
import { Pronunciation } from '../../shared/pronunciation';
import { WordLookup } from '../../shared/word-lookup';
import { PetStore } from '../pet/pet-store';
import { PhrasePanel } from './phrase-panel';
import { Token, baseForms, normalizeWord, paragraphsOf, phrase, sentenceAround, tokenize } from './tokens';

/** Без Plus «+ слово» собирает выражение до 5 слов (фразовые глаголы, идиомы) — как было всегда. */
export const FREE_SELECTION_WORDS = 5;
/** Сколько слов ищем в словаре как одно выражение; длиннее — это уже отрывок, его разбираем по словам. */
const LOOKUP_WORDS = 6;

interface Selection {
  paragraph: number;
  from: number;
  to: number;
}

/**
 * Читалка: каждое слово кликабельно. Нажали — снизу карточка: перевод, транскрипция, озвучка, «в мои слова».
 * «+ слово» расширяет выделение на следующее (put → put off, jump → jump to conclusions).
 * Слова из личного словаря подчёркнуты точками.
 */
@Component({
  selector: 'app-reader',
  imports: [DatePipe, NgIcon, WordLookup, PhrasePanel, HlmButtonImports],
  providers: [provideIcons({ lucideCheck, lucideChevronsLeft, lucideChevronsRight, lucidePause, lucideTextSelect, lucideVolume2, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .w {
      border-radius: 0.375rem;
      padding: 0 1px;
      cursor: pointer;
      transition: background-color 0.15s;
    }
    .w:hover {
      background: color-mix(in oklch, var(--primary) 12%, transparent);
    }
    .w.known {
      text-decoration: underline dotted color-mix(in oklch, var(--primary) 70%, transparent);
      text-underline-offset: 4px;
      text-decoration-thickness: 2px;
    }
    .w.on {
      background: color-mix(in oklch, var(--primary) 25%, transparent);
    }
    .ranging .w:hover {
      outline: 2px dashed color-mix(in oklch, var(--primary) 60%, transparent);
    }
  `,
  template: `
    <div class="flex flex-col gap-4 pb-[45vh]">
      <div class="flex flex-wrap items-center gap-2">
        @if (pronunciation.supported) {
          <button hlmBtn variant="outline" size="sm" type="button" (click)="toggleListen()">
            <ng-icon [name]="listening() ? 'lucidePause' : 'lucideVolume2'" />
            {{ listening() ? 'Остановить' : 'Слушать текст' }}
          </button>
        }
        <p class="text-muted-foreground text-sm">Нажмите на слово — перевод и «в мои слова». Подчёркнуты слова из вашего словаря.</p>
        @if (ranging()) {
          <p class="text-primary w-full text-sm font-medium" role="status">Нажмите на последнее слово отрывка.</p>
        }
      </div>

      <article class="flex flex-col gap-4 text-lg leading-relaxed" lang="en" [class.ranging]="ranging()">
        @for (p of paragraphs(); track $index; let pi = $index) {
          <p>
            @for (t of p; track $index) {
              @if (t.word) {
                <span
                  class="w"
                  role="button"
                  tabindex="0"
                  [class.known]="isKnown(t.text)"
                  [class.on]="isSelected(pi, t.index)"
                  (click)="select(pi, t.index, $event.shiftKey)"
                  (keydown.enter)="select(pi, t.index)"
                  >{{ t.text }}</span
                >
              } @else {<ng-container>{{ t.text }}</ng-container>}
            }
          </p>
        }
      </article>

      <!-- Дочитал — питомец благодарит: просьба «почитай мне», кресло в комнате. -->
      <div class="flex flex-wrap items-center gap-3 border-t pt-4">
        @if (readAt(); as at) {
          <p class="text-success flex items-center gap-1.5 text-sm font-medium">
            <ng-icon name="lucideCheck" /> Текст прочитан
            @if (at !== 'now') {
              <span class="text-muted-foreground font-normal">· {{ at | date: 'dd.MM.yyyy' }}</span>
            }
          </p>
        } @else {
          <button hlmBtn variant="outline" type="button" [disabled]="saving()" (click)="markRead()"><ng-icon name="lucideCheck" /> Я дочитал(а)</button>
          <p class="text-muted-foreground text-sm">Отметьте — питомец тоже любит, когда ему читают.</p>
        }
      </div>
    </div>

    @if (query(); as q) {
      <aside
        class="bg-popover text-popover-foreground fixed inset-x-0 bottom-0 z-20 mx-auto max-h-[60vh] w-full max-w-3xl overflow-y-auto rounded-t-3xl border-t p-4 shadow-2xl sm:bottom-4 sm:rounded-3xl sm:border"
        aria-label="Слово из текста"
      >
        <div class="mb-2 flex flex-wrap items-center gap-x-1 gap-y-1">
          <span class="text-muted-foreground me-1 min-w-0 text-sm">Выделено: <b class="text-foreground" lang="en">{{ q }}</b></span>
          <div class="ms-auto flex flex-wrap items-center gap-1">
            @if (canShrink()) {
              <button hlmBtn variant="ghost" size="sm" type="button" (click)="shrink()" title="Убрать последнее слово">
                <ng-icon name="lucideChevronsLeft" /> − слово
              </button>
            }
            @if (canExtend()) {
              <button hlmBtn variant="ghost" size="sm" type="button" (click)="extend()" title="Добавить следующее слово — для фраз и фразовых глаголов">
                <ng-icon name="lucideChevronsRight" /> + слово
              </button>
            }
            @if (plus.visible() && !isSentence()) {
              <button hlmBtn variant="ghost" size="sm" type="button" (click)="selectSentence()" title="Выделить всё предложение">
                <ng-icon name="lucideTextSelect" /> Предложение
                @if (plus.active() === false) { <span class="text-violet-600 dark:text-violet-300" aria-label="Plus">✦</span> }
              </button>
            }
            @if (plus.visible()) {
              <button hlmBtn variant="ghost" size="sm" type="button" [class.text-primary]="ranging()" (click)="toggleRange()" title="Выделить отрывок: нажмите на последнее слово (на компьютере — Shift+клик)">
                Выделить до…
                @if (plus.active() === false) { <span class="text-violet-600 dark:text-violet-300" aria-label="Plus">✦</span> }
              </button>
            }
            <button hlmBtn variant="ghost" size="icon" type="button" aria-label="Закрыть" (click)="close()">
              <ng-icon name="lucideX" />
            </button>
          </div>
        </div>
        @if (wordCount() <= lookupWords) {
          <app-word-lookup [text]="q" [context]="sentence()" [showOwnWordLink]="false" (wordAdded)="remember($event.text)" />
        }
        @if (plus.visible() && wordCount() > 1) {
          <div [class.mt-3]="wordCount() <= lookupWords" [class.border-t]="wordCount() <= lookupWords" [class.pt-3]="wordCount() <= lookupWords">
            <app-phrase-panel [text]="q" [context]="sentence()" (wordAdded)="remember($event)" />
          </div>
        }
      </aside>
    }
  `,
})
export class Reader {
  private readonly api = inject(Api);
  private readonly petStore = inject(PetStore);
  protected readonly pronunciation = inject(Pronunciation);
  protected readonly plus = inject(PlusStatus);
  protected readonly lookupWords = LOOKUP_WORDS;
  /** «Выделить до…»: следующее нажатие на слово — конец отрывка. */
  protected readonly ranging = signal(false);

  readonly body = input.required<string>();
  /** Текст из библиотеки: отметка «прочитано» сохраняется на сервере. Свой текст — без id, отметка только на этот раз. */
  readonly textId = input<string | null>(null);
  /** Когда текст уже отмечен прочитанным (с сервера). */
  readonly readAtInput = input<string | null>(null, { alias: 'readAt' });
  /** Дата отметки; 'now' — свой текст, отмеченный только что. */
  protected readonly readAt = linkedSignal<string | null>(() => this.readAtInput());
  protected readonly saving = signal(false);

  protected readonly paragraphs = computed<Token[][]>(() => paragraphsOf(this.body()).map(tokenize));
  protected readonly selection = signal<Selection | null>(null);
  protected readonly listening = signal(false);
  private readonly known = signal<ReadonlySet<string>>(new Set());

  protected readonly query = computed(() => {
    const s = this.selection();
    return s ? phrase(this.paragraphs()[s.paragraph], s.from, s.to) : null;
  });
  protected readonly wordCount = computed(() => {
    const s = this.selection();
    return s ? s.to - s.from + 1 : 0;
  });
  /** Без Plus — до 5 слов, как раньше; с Plus — до конца абзаца. */
  protected readonly canExtend = computed(() => {
    const s = this.selection();
    if (!s || (this.plus.active() !== true && this.wordCount() >= FREE_SELECTION_WORDS)) return false;
    return this.paragraphs()[s.paragraph].some((t) => t.word && t.index === s.to + 1);
  });
  protected readonly canShrink = computed(() => this.wordCount() > 1);
  /** Предложение, в котором начинается выделение, — пример к сохранённой фразе. */
  protected readonly sentence = computed(() => {
    const s = this.selection();
    if (!s) return '';
    const tokens = this.paragraphs()[s.paragraph];
    const around = sentenceAround(tokens, s.from);
    return phrase(tokens, around.from, Math.max(around.to, s.to));
  });
  protected readonly isSentence = computed(() => {
    const s = this.selection();
    if (!s) return false;
    const around = sentenceAround(this.paragraphs()[s.paragraph], s.from);
    return s.from <= around.from && s.to >= around.to;
  });

  protected async markRead(): Promise<void> {
    const id = this.textId();
    let firstTime = true;
    if (id) {
      this.saving.set(true);
      try {
        const result = await this.api.invoke(markReadingTextRead, { id });
        this.readAt.set(result.readAt);
        firstTime = result.firstTime;
      } catch (e) {
        toast.error(problemMessage(e, 'Не удалось сохранить отметку. Попробуйте ещё раз.'));
        return;
      } finally {
        this.saving.set(false);
      }
    } else {
      this.readAt.set('now');
    }
    // Питомец благодарит только за первое прочтение текста.
    if (!firstTime) return;
    const done = await this.petStore.record('Reading');
    if (done.length > 0) toast.success('Питомец благодарит за текст!', { description: 'Просьба выполнена — угощения уже у него.' });
  }

  constructor() {
    void this.api
      .invoke(listMyWordTexts)
      .then((texts) => this.known.set(new Set(texts)))
      .catch(() => undefined);
  }

  protected isKnown(word: string): boolean {
    const known = this.known();
    return known.size > 0 && baseForms(word).some((f) => known.has(f));
  }

  protected isSelected(paragraph: number, index: number): boolean {
    const s = this.selection();
    return !!s && s.paragraph === paragraph && index >= s.from && index <= s.to;
  }

  /** Нажатие на слово; в режиме «Выделить до…» или с Shift — конец отрывка в том же абзаце. */
  protected select(paragraph: number, index: number, shift = false): void {
    const s = this.selection();
    if ((this.ranging() || (shift && this.plus.visible())) && s && s.paragraph === paragraph) {
      this.ranging.set(false);
      this.selection.set({ paragraph, from: Math.min(s.from, index), to: Math.max(s.to, index) });
      return;
    }
    this.ranging.set(false);
    this.selection.set(s && s.paragraph === paragraph && s.from === index && s.to === index ? null : { paragraph, from: index, to: index });
  }

  protected extend(): void {
    this.selection.update((s) => (s ? { ...s, to: s.to + 1 } : s));
  }

  protected shrink(): void {
    this.selection.update((s) => (s && s.to > s.from ? { ...s, to: s.to - 1 } : s));
  }

  protected selectSentence(): void {
    const s = this.selection();
    if (!s) return;
    const around = sentenceAround(this.paragraphs()[s.paragraph], s.from);
    this.selection.set({ paragraph: s.paragraph, from: around.from, to: Math.max(around.to, s.to) });
  }

  protected toggleRange(): void {
    this.ranging.update((on) => !on);
  }

  protected close(): void {
    this.ranging.set(false);
    this.selection.set(null);
  }

  protected remember(text: string): void {
    this.known.update((set) => new Set(set).add(normalizeWord(text)));
  }

  protected toggleListen(): void {
    if (this.listening()) {
      speechSynthesis.cancel();
      this.listening.set(false);
      return;
    }
    const text = paragraphsOf(this.body()).join('\n\n');
    const utterance = new SpeechSynthesisUtterance(text);
    utterance.lang = 'en-GB';
    utterance.rate = 0.95;
    utterance.onend = () => this.listening.set(false);
    utterance.onerror = () => this.listening.set(false);
    speechSynthesis.cancel();
    speechSynthesis.speak(utterance);
    this.listening.set(true);
  }
}
