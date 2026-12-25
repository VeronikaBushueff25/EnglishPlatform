import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, output, resource, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck, lucidePlus, lucideSnail, lucideVolume2 } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { lookupWord } from '../../core/api/fn/dictionary/lookup-word';
import { addMyWord } from '../../core/api/fn/my-words/add-my-word';
import { glossPhrase } from '../../core/api/fn/reading/gloss-phrase';
import { GlossWordDto } from '../../core/api/models/gloss-word-dto';
import { problemMessage } from '../../core/http/problem';
import { PlusStatus, isPlusRequired } from '../../shared/plus-status';
import { PlusUpsell } from '../../shared/plus-upsell';
import { Pronunciation } from '../../shared/pronunciation';
import { fromBase } from '../dictionary/vocabulary-labels';

/** Сколько слов без перевода дозапрашиваем во внешнем словаре (по одному, чтобы не упереться в лимит). */
const MAX_LOOKUPS = 15;

/**
 * Слово из текста — это само слово словаря или его правильная форма: stayed → stay, studies → study, making → make.
 * Неправильные формы (went → go) не принимаем: лучше «—», чем чужое слово (the → thee).
 */
export function isFormOf(text: string, lemma: string): boolean {
  if (text === lemma) return true;
  if (text.length <= lemma.length) return false;
  const stem = /[ey]$/.test(lemma) && lemma.length > 3 ? lemma.slice(0, -1) : lemma;
  return text.startsWith(stem) && /^(s|es|ies|d|ed|ied|ing|er|est|ier|iest|\w?ed|\w?ing)$/.test(text.slice(stem.length));
}

/** Фраза влезает в словарь (как у общей базы, до 128 символов). */
export const MAX_PHRASE_LENGTH = 128;

/**
 * Выделено несколько слов (Plus): озвучка обычная и медленная, перевод каждого слова из базы с «+», сохранить фразу
 * со своим переводом. Без Plus — озвучка и приглашение в Plus.
 */
@Component({
  selector: 'app-phrase-panel',
  imports: [FormsModule, NgIcon, PlusUpsell, HlmButtonImports, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideCheck, lucidePlus, lucideSnail, lucideVolume2 })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-3">
      @if (pronunciation.supported) {
        <div class="flex flex-wrap gap-2">
          <button hlmBtn variant="outline" size="sm" type="button" (click)="speak(0.95)"><ng-icon name="lucideVolume2" /> Слушать</button>
          <button hlmBtn variant="outline" size="sm" type="button" (click)="speak(0.6)"><ng-icon name="lucideSnail" /> Медленно</button>
        </div>
      }

      @if (locked()) {
        <app-plus-upsell title="Фразы и предложения — в Plus" message="Перевод каждого слова выделенного отрывка и сохранение фразы в словарь. Одно слово и короткие выражения переводятся бесплатно, как и раньше." />
      } @else if (gloss.isLoading()) {
        <div class="text-muted-foreground flex items-center gap-2 text-sm"><hlm-spinner aria-label="Разбираем" /> Разбираем по словам…</div>
      } @else if (words().length > 0) {
        <section aria-label="По словам">
          <h3 class="text-muted-foreground mb-1.5 text-xs font-medium tracking-wide uppercase">По словам</h3>
          <ul class="flex flex-col divide-y text-sm">
            @for (w of words(); track $index) {
              <li class="flex items-center gap-2 py-1.5">
                <span class="min-w-0 flex-1">
                  <b lang="en">{{ w.text }}</b>
                  @if (w.lemma && w.lemma.toLowerCase() !== w.text.toLowerCase()) {
                    <span class="text-muted-foreground" lang="en"> ← {{ w.lemma }}</span>
                  }
                  <span class="text-muted-foreground"> — </span>
                  <span translate="no">{{ w.translations.length ? w.translations.join(', ') : '—' }}</span>
                </span>
                @if (w.lexemeId; as id) {
                  @if (added().has(id)) {
                    <ng-icon name="lucideCheck" class="text-success shrink-0" aria-label="В словаре" />
                  } @else {
                    <button hlmBtn variant="ghost" size="icon" type="button" class="size-8 shrink-0" [attr.aria-label]="'В мои слова: ' + (w.lemma ?? w.text)" (click)="addWord(id, w.lemma ?? w.text)">
                      <ng-icon name="lucidePlus" />
                    </button>
                  }
                }
              </li>
            }
          </ul>
          <p class="text-muted-foreground mt-1.5 text-xs">Переводы отдельных слов из словаря Owlish. Смысл фразы целиком может отличаться — особенно у идиом.</p>
        </section>

        @if (text().length <= maxPhrase) {
          @if (saved()) {
            <p class="text-success flex items-center gap-1.5 text-sm font-medium"><ng-icon name="lucideCheck" /> Фраза в вашем словаре</p>
          } @else {
            <form class="flex flex-wrap gap-2" (submit)="$event.preventDefault(); savePhrase()">
              <input hlmInput name="translation" class="min-w-0 flex-1" aria-label="Перевод фразы" placeholder="Ваш перевод фразы" [ngModel]="translation()" (ngModelChange)="translation.set($event)" />
              <button hlmBtn size="sm" type="submit" class="h-9" [disabled]="busy() || !translation().trim()"><ng-icon name="lucidePlus" /> Фразу в словарь</button>
            </form>
          }
        }
      }
    </div>
  `,
})
export class PhrasePanel {
  private readonly api = inject(Api);
  private readonly plus = inject(PlusStatus);
  protected readonly pronunciation = inject(Pronunciation);

  readonly text = input.required<string>();
  /** Предложение, из которого взята фраза, — пример к сохранённой фразе. */
  readonly context = input<string>('');
  readonly wordAdded = output<string>();

  protected readonly maxPhrase = MAX_PHRASE_LENGTH;
  protected readonly translation = signal('');
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly added = signal<ReadonlySet<string>>(new Set());
  /** Сервер ответил «нужен Plus» (статус подписки мог быть ещё неизвестен). */
  private readonly denied = signal(false);

  protected readonly locked = computed(() => this.plus.active() === false || this.denied());
  protected readonly gloss = resource({
    params: () => (this.plus.active() === false ? undefined : { text: this.text() }),
    loader: async ({ params }) => {
      this.saved.set(false);
      this.translation.set('');
      try {
        return await this.api.invoke(glossPhrase, { body: { text: params.text } });
      } catch (e) {
        if (isPlusRequired(e)) {
          this.denied.set(true);
          return { words: [] };
        }
        throw e;
      }
    },
  });
  /** Переводы, найденные во внешнем словаре для слов, которых не было в базе: слово (в нижнем регистре) → строка. */
  private readonly found = signal<ReadonlyMap<string, GlossWordDto>>(new Map());
  protected readonly words = computed<GlossWordDto[]>(() => {
    const words = this.gloss.hasValue() ? this.gloss.value().words : [];
    const found = this.found();
    return words.map((w) => {
      const hit = w.translations.length ? null : found.get(w.text.toLowerCase());
      return hit ? { ...hit, text: w.text } : w;
    });
  });
  private lookupRun = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.lookupRun++);
    // Слов нет в базе — ищем их по одному во внешнем словаре (как при нажатии на слово), заодно они попадут в базу.
    effect(() => {
      const words = this.gloss.hasValue() ? this.gloss.value().words : [];
      untracked(() => void this.lookupMissing(words));
    });
  }

  private async lookupMissing(words: GlossWordDto[]): Promise<void> {
    const run = ++this.lookupRun;
    this.found.set(new Map());
    const missing = [...new Set(words.filter((w) => w.translations.length === 0).map((w) => w.text.toLowerCase()))].slice(0, MAX_LOOKUPS);
    for (const text of missing) {
      if (run !== this.lookupRun) return;
      try {
        const result = await this.api.invoke(lookupWord, { text });
        // Только само слово или его начальная форма (stayed → stay); «the» не должно стать «thee».
        const exact = result.items.filter((i) => isFormOf(text, i.text.toLowerCase()));
        const item = exact.find((i) => i.type === 'Word' && i.translations.length > 0) ?? exact.find((i) => i.translations.length > 0);
        if (!item || run !== this.lookupRun) continue;
        const row: GlossWordDto = {
          text,
          lemma: item.text,
          translations: item.translations.slice(0, 3).map((t) => t.text),
          transcription: item.transcription ?? null,
          level: item.level ?? null,
          lexemeId: item.id,
        };
        this.found.update((m) => new Map(m).set(text, row));
      } catch {
        // словарь не ответил — оставим «—»
      }
    }
  }

  protected speak(rate: number): void {
    this.pronunciation.speak(this.text(), null, rate);
  }

  protected async addWord(lexemeId: string, text: string): Promise<void> {
    try {
      await this.api.invoke(addMyWord, { body: fromBase(lexemeId) });
      this.added.update((s) => new Set(s).add(lexemeId));
      this.wordAdded.emit(text);
      toast.success(`«${text}» в вашем словаре`);
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось добавить слово.'));
    }
  }

  protected async savePhrase(): Promise<void> {
    this.busy.set(true);
    const context = this.context().trim();
    try {
      await this.api.invoke(addMyWord, {
        body: {
          lexemeId: null,
          text: this.text(),
          type: 'Phrase',
          translations: [this.translation().trim()],
          example: context && context !== this.text() ? context.slice(0, 512) : null,
          exampleTranslation: null,
          note: null,
          transcription: null,
        },
      });
      this.saved.set(true);
      this.wordAdded.emit(this.text());
      toast.success('Фраза в вашем словаре');
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось сохранить фразу.'));
    } finally {
      this.busy.set(false);
    }
  }
}
