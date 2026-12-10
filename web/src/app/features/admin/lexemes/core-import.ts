import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideDatabaseZap, lucideSquare } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmCheckboxImports } from '@spartan-ng/helm/checkbox';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { cancelCoreImport } from '../../../core/api/fn/admin-vocabulary/cancel-core-import';
import { getCoreImport } from '../../../core/api/fn/admin-vocabulary/get-core-import';
import { startCoreImport } from '../../../core/api/fn/admin-vocabulary/start-core-import';
import { CefrLevel } from '../../../core/api/models/cefr-level';
import { CoreImportStatusDto } from '../../../core/api/models/core-import-status-dto';
import { LexemeType } from '../../../core/api/models/lexeme-type';
import { problemMessage } from '../../../core/http/problem';
import { TopicChoice, TopicPicker } from '../../dictionary/topic-picker';
import { PARTS_OF_SPEECH, PART_OF_SPEECH_LABELS, PartOfSpeechValue } from '../../dictionary/vocabulary-labels';

const LEVELS: CefrLevel[] = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];

/** Что пополнять: слова — из списков CEFR, выражения — из списков Викисловаря. */
export const IMPORT_TYPES: { value: LexemeType; label: string }[] = [
  { value: 'Word', label: 'Слова (списки CEFR)' },
  { value: 'PhrasalVerb', label: 'Фразовые глаголы' },
  { value: 'Idiom', label: 'Идиомы' },
  { value: 'Phrase', label: 'Фразы' },
];

/** Сколько добавить за запуск; 0 — все. */
export const IMPORT_LIMITS = [50, 100, 500, 1000, 0];

/**
 * Пополнение общей базы в фоне: слова CEFR выбранных уровней и части речи, фразовые глаголы, идиомы, фразы или слова
 * темы — с переводами, транскрипцией и примерами из словаря. Пока идёт — статус обновляется каждые 3 секунды.
 */
@Component({
  selector: 'app-core-import',
  imports: [NgIcon, TopicPicker, HlmButtonImports, HlmCardImports, HlmCheckboxImports, HlmNativeSelectImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideDatabaseZap, lucideSquare })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section hlmCard>
      <div hlmCardHeader>
        <h2 hlmCardTitle class="flex items-center gap-2"><ng-icon name="lucideDatabaseZap" /> Пополнить базу</h2>
        <p hlmCardDescription>
          Слова из списков уровней CEFR (около 10 тысяч), фразовые глаголы, идиомы и фразы из Викисловаря или слова
          выбранной темы — с переводами и транскрипцией. Сначала самые употребительные; уже имеющиеся пропускаются,
          добавленные помечаются «проверить». Около 2 слов в секунду.
          @if (status(); as s) {
            Сейчас в базе: <b>{{ s.baseSize }}</b>.
          }
        </p>
      </div>
      <div hlmCardContent class="flex flex-col gap-3">
        @if (status(); as s) {
          @if (s.running) {
            @if (s.label) {
              <p class="text-sm font-medium">{{ s.label }}</p>
            }
            @if (+s.total > 0) {
              <div class="flex items-center gap-3">
                <div class="bg-muted h-2 flex-1 overflow-hidden rounded-full">
                  <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="progress(s)"></div>
                </div>
                <span class="text-muted-foreground text-sm tabular-nums">{{ s.processed }} / {{ s.total }}</span>
              </div>
            }
            <p class="text-muted-foreground flex items-center gap-2 text-sm">
              <hlm-spinner aria-label="Идёт" /> Добавлено {{ s.added }}, нет в словаре {{ s.missing }}
              @if (s.current) {
                · сейчас «{{ s.current }}»
              }
            </p>
            <button hlmBtn variant="outline" size="sm" type="button" class="self-start" (click)="cancel()">
              <ng-icon name="lucideSquare" /> Остановить
            </button>
          } @else {
            @if (s.finishedAt) {
              <p class="text-muted-foreground text-sm">
                Прошлый запуск{{ s.label ? ' (' + s.label + ')' : '' }}: проверено {{ s.processed }}, добавлено {{ s.added }}.
                @if (s.note) {
                  <span class="text-destructive">{{ s.note }}</span>
                }
              </p>
            }

            <div class="grid gap-3 sm:grid-cols-2">
              <label class="flex flex-col gap-1 text-sm">
                <span class="text-muted-foreground">Что пополнять</span>
                <hlm-native-select class="w-full" selectClass="h-10" aria-label="Что пополнять" [value]="type()" (valueChange)="type.set($any($event || 'Word'))">
                  @for (t of types; track t.value) {
                    <option [value]="t.value">{{ t.label }}</option>
                  }
                </hlm-native-select>
              </label>
              <label class="flex flex-col gap-1 text-sm">
                <span class="text-muted-foreground">Сколько добавить</span>
                <hlm-native-select class="w-full" selectClass="h-10" aria-label="Сколько добавить" [value]="'' + limit()" (valueChange)="limit.set(+($event ?? 0))">
                  @for (n of limits; track n) {
                    <option [value]="'' + n">{{ n === 0 ? 'Все' : n }}</option>
                  }
                </hlm-native-select>
              </label>
            </div>

            <div class="flex flex-col gap-1 text-sm">
              <span class="text-muted-foreground">Тема (необязательно)</span>
              <app-topic-picker [current]="topic()?.name ?? null" (picked)="topic.set($event)" (cleared)="topic.set(null)" />
            </div>

            @if (type() === 'Word') {
              <label class="flex flex-col gap-1 text-sm sm:max-w-xs">
                <span class="text-muted-foreground">Часть речи</span>
                <hlm-native-select class="w-full" selectClass="h-10" aria-label="Часть речи" [value]="partOfSpeech()" (valueChange)="partOfSpeech.set($any($event ?? ''))">
                  <option value="">Любая</option>
                  @for (p of partsOfSpeech; track p) {
                    <option [value]="p">{{ partLabels[p] }}</option>
                  }
                </hlm-native-select>
              </label>

              @if (!topic()) {
                <div class="flex flex-wrap gap-3" role="group" aria-label="Уровни">
                  @for (level of levels; track level) {
                    <label class="flex items-center gap-2 text-sm">
                      <hlm-checkbox [checked]="chosen().has(level)" (checkedChange)="toggle(level, $event)" />
                      {{ level }}
                    </label>
                  }
                </div>
              }
            }

            <p class="text-muted-foreground text-xs">{{ hint() }}</p>
            <button hlmBtn size="sm" type="button" class="self-start" [disabled]="!canStart() || busy()" (click)="start()">
              Пополнить
            </button>
          }
        }
      </div>
    </section>
  `,
})
export class CoreImport {
  private readonly api = inject(Api);

  protected readonly levels = LEVELS;
  protected readonly types = IMPORT_TYPES;
  protected readonly limits = IMPORT_LIMITS;
  protected readonly partsOfSpeech = PARTS_OF_SPEECH;
  protected readonly partLabels = PART_OF_SPEECH_LABELS;

  protected readonly chosen = signal<ReadonlySet<CefrLevel>>(new Set<CefrLevel>(['A1', 'A2', 'B1', 'B2']));
  protected readonly type = signal<LexemeType>('Word');
  protected readonly partOfSpeech = signal<PartOfSpeechValue | ''>('');
  protected readonly limit = signal(100);
  protected readonly topic = signal<TopicChoice | null>(null);

  protected readonly status = signal<CoreImportStatusDto | null>(null);
  protected readonly busy = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly canStart = computed(() => !!this.topic() || this.type() !== 'Word' || this.chosen().size > 0);

  protected readonly hint = computed(() => {
    const topic = this.topic();
    const what = IMPORT_HINT_TYPES[this.type()];
    if (topic) return `Возьмём ${what} темы «${topic.name}», самые употребительные первыми.`;
    if (this.type() === 'Word') return 'Слова выбранных уровней CEFR, самые употребительные первыми.';
    return `Возьмём ${what} из списков Викисловаря и оставим те, что словарь сам относит к этому типу.`;
  });

  constructor() {
    void this.refresh();
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected progress(s: CoreImportStatusDto): number {
    return +s.total ? Math.min(100, (+s.processed / +s.total) * 100) : 0;
  }

  protected toggle(level: CefrLevel, on: boolean): void {
    this.chosen.update((set) => {
      const next = new Set(set);
      if (on) {
        next.add(level);
      } else {
        next.delete(level);
      }
      return next;
    });
  }

  protected async start(): Promise<void> {
    this.busy.set(true);
    const topic = this.topic();
    try {
      await this.api.invoke(startCoreImport, {
        body: {
          levels: LEVELS.filter((l) => this.chosen().has(l)),
          limit: this.limit() || null,
          type: this.type(),
          partOfSpeech: this.type() === 'Word' && this.partOfSpeech() ? (this.partOfSpeech() as PartOfSpeechValue) : null,
          topic: topic ? (topic.slug ?? topic.query) : null,
        },
      });
      toast.success('Пополнение базы запущено');
      await this.refresh();
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось запустить.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async cancel(): Promise<void> {
    await this.api.invoke(cancelCoreImport);
    await this.refresh();
  }

  private async refresh(): Promise<void> {
    clearTimeout(this.timer);
    try {
      const status = await this.api.invoke(getCoreImport);
      this.status.set(status);
      if (status.running) {
        this.timer = setTimeout(() => void this.refresh(), 3000);
      }
    } catch {
      this.timer = setTimeout(() => void this.refresh(), 10000);
    }
  }
}

/** Как назвать выбранный тип в подсказке: «Возьмём идиомы…». */
const IMPORT_HINT_TYPES: Record<LexemeType, string> = {
  Word: 'слова',
  PhrasalVerb: 'фразовые глаголы',
  Idiom: 'идиомы',
  Phrase: 'фразы',
};
