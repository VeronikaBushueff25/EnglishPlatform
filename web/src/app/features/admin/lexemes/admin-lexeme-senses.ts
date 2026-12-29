import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowDown, lucideArrowUp, lucidePlus, lucideRefreshCw, lucideX } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { adminRebuildLexemeSenses } from '../../../core/api/fn/admin-vocabulary/admin-rebuild-lexeme-senses';
import { adminSaveLexemeSenses } from '../../../core/api/fn/admin-vocabulary/admin-save-lexeme-senses';
import { LexemeDto } from '../../../core/api/models/lexeme-dto';
import { PartOfSpeech } from '../../../core/api/models/part-of-speech';
import { problemMessage } from '../../../core/http/problem';
import { PARTS_OF_SPEECH, PART_OF_SPEECH_LABELS } from '../../dictionary/vocabulary-labels';

interface EditableSense {
  translations: string;
  partOfSpeech: PartOfSpeech | '';
  hint: string;
  example: string;
  exampleTranslation: string;
}

const MAX_SENSES = 6;

/**
 * Значения многозначного слова в админке: порядок (первое — главное), переводы, подсказка, пример значения.
 * Меньше двух значений — слово однозначное. Номера значений у слов учеников пересчитываются на сервере.
 */
@Component({
  selector: 'app-admin-lexeme-senses',
  imports: [FormsModule, NgIcon, HlmButtonImports, HlmCardImports, HlmInputImports, HlmNativeSelectImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideArrowDown, lucideArrowUp, lucidePlus, lucideRefreshCw, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section hlmCard>
      <div hlmCardHeader>
        <h2 class="font-semibold">Значения</h2>
        <p class="text-muted-foreground text-sm">
          У многозначного слова ученик выбирает значение, в котором встретил его, и учит каждое отдельно. Первое значение — главное.
          Пример значения нужен для заданий «значение в контексте» — в нём должно быть само слово.
        </p>
      </div>
      <div hlmCardContent class="flex flex-col gap-3">
        @if (senses().length === 0) {
          <p class="text-muted-foreground text-sm">Значения не разобраны — слово показывается с общим списком переводов.</p>
        }
        @for (s of senses(); track $index; let i = $index; let last = $last) {
          <div class="flex flex-col gap-2 rounded-2xl border p-3">
            <div class="flex items-center gap-1">
              <span class="text-muted-foreground w-5 text-sm tabular-nums">{{ i + 1 }}</span>
              <input hlmInput class="h-9 min-w-0 flex-1" [attr.aria-label]="'Переводы значения ' + (i + 1)" placeholder="Переводы через запятую (до трёх)"
                     [ngModel]="s.translations" (ngModelChange)="patch(i, { translations: $event })" />
              <button hlmBtn variant="ghost" size="icon" type="button" class="size-8" aria-label="Выше" [disabled]="i === 0" (click)="move(i, -1)"><ng-icon name="lucideArrowUp" /></button>
              <button hlmBtn variant="ghost" size="icon" type="button" class="size-8" aria-label="Ниже" [disabled]="last" (click)="move(i, 1)"><ng-icon name="lucideArrowDown" /></button>
              <button hlmBtn variant="ghost" size="icon" type="button" class="size-8" aria-label="Убрать значение" (click)="remove(i)"><ng-icon name="lucideX" /></button>
            </div>
            <div class="grid gap-2 sm:grid-cols-[10rem_1fr]">
              <select hlmNativeSelect class="h-9" [attr.aria-label]="'Часть речи значения ' + (i + 1)" [ngModel]="s.partOfSpeech" (ngModelChange)="patch(i, { partOfSpeech: $event })">
                <option value="">Часть речи</option>
                @for (p of parts; track p) {
                  <option [value]="p">{{ partLabels[p] }}</option>
                }
              </select>
              <input hlmInput class="h-9" lang="en" [attr.aria-label]="'Подсказка значения ' + (i + 1)" placeholder="Подсказка: to be in charge of" maxlength="120"
                     [ngModel]="s.hint" (ngModelChange)="patch(i, { hint: $event })" />
            </div>
            <input hlmInput class="h-9" lang="en" [attr.aria-label]="'Пример значения ' + (i + 1)" placeholder="Пример: She runs a small shop." maxlength="512"
                   [ngModel]="s.example" (ngModelChange)="patch(i, { example: $event })" />
            <input hlmInput class="h-9" [attr.aria-label]="'Перевод примера ' + (i + 1)" placeholder="Перевод примера" maxlength="512"
                   [ngModel]="s.exampleTranslation" (ngModelChange)="patch(i, { exampleTranslation: $event })" />
          </div>
        }
        <div class="flex flex-wrap gap-2">
          @if (senses().length < maxSenses) {
            <button hlmBtn variant="outline" size="sm" type="button" (click)="add()"><ng-icon name="lucidePlus" /> Значение</button>
          }
          <button hlmBtn variant="ghost" size="sm" type="button" [disabled]="busy()" (click)="rebuild()"
                  title="Разобрать заново из Викисловаря вокруг переводов слова">
            <ng-icon name="lucideRefreshCw" /> Из Викисловаря
          </button>
          <button hlmBtn size="sm" type="button" class="ms-auto" [disabled]="busy() || !dirty()" (click)="save()">
            @if (busy()) {
              <hlm-spinner aria-label="Сохраняем" />
            }
            Сохранить значения
          </button>
        </div>
      </div>
    </section>
  `,
})
export class AdminLexemeSenses {
  private readonly api = inject(Api);

  readonly lexeme = input.required<LexemeDto>();

  protected readonly parts = PARTS_OF_SPEECH;
  protected readonly partLabels = PART_OF_SPEECH_LABELS;
  protected readonly maxSenses = MAX_SENSES;
  protected readonly senses = signal<EditableSense[]>([]);
  protected readonly dirty = signal(false);
  protected readonly busy = signal(false);

  constructor() {
    effect(() => this.fill(this.lexeme()));
  }

  protected patch(index: number, change: Partial<EditableSense>): void {
    this.senses.update((list) => list.map((s, i) => (i === index ? { ...s, ...change } : s)));
    this.dirty.set(true);
  }

  protected move(index: number, by: number): void {
    this.senses.update((list) => {
      const next = [...list];
      [next[index], next[index + by]] = [next[index + by], next[index]];
      return next;
    });
    this.dirty.set(true);
  }

  protected remove(index: number): void {
    this.senses.update((list) => list.filter((_, i) => i !== index));
    this.dirty.set(true);
  }

  protected add(): void {
    this.senses.update((list) => [...list, { translations: '', partOfSpeech: this.lexeme().partOfSpeech ?? '', hint: '', example: '', exampleTranslation: '' }]);
    this.dirty.set(true);
  }

  protected async save(): Promise<void> {
    const senses = this.senses()
      .map((s) => ({
        translations: s.translations.split(',').map((t) => t.trim()).filter(Boolean).slice(0, 3),
        partOfSpeech: s.partOfSpeech || null,
        hint: s.hint.trim() || null,
        example: s.example.trim() || null,
        exampleTranslation: s.exampleTranslation.trim() || null,
      }))
      .filter((s) => s.translations.length > 0);
    await this.run(() => this.api.invoke(adminSaveLexemeSenses, { id: this.lexeme().id, body: { senses } }), 'Значения сохранены');
  }

  protected rebuild(): Promise<void> {
    return this.run(() => this.api.invoke(adminRebuildLexemeSenses, { id: this.lexeme().id }), 'Значения разобраны заново');
  }

  private async run(call: () => Promise<LexemeDto>, done: string): Promise<void> {
    this.busy.set(true);
    try {
      const lexeme = await call();
      this.fill(lexeme);
      toast.success(done, { description: lexeme.senses.length > 1 ? `Значений: ${lexeme.senses.length}` : 'Слово однозначное — показывается общий список переводов.' });
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось сохранить значения.'));
    } finally {
      this.busy.set(false);
    }
  }

  private fill(lexeme: LexemeDto): void {
    this.senses.set(
      lexeme.senses.map((s) => ({
        translations: s.translations.join(', '),
        partOfSpeech: s.partOfSpeech ?? '',
        hint: s.hint ?? '',
        example: s.example?.text ?? '',
        exampleTranslation: s.example?.translation ?? '',
      })),
    );
    this.dirty.set(false);
  }
}
