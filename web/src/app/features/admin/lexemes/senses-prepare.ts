import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideSplit } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { adminPrepareSenses } from '../../../core/api/fn/admin-vocabulary/admin-prepare-senses';
import { PrepareSensesResult } from '../../../core/api/models/prepare-senses-result';
import { problemMessage } from '../../../core/http/problem';

/** Админка → слова: подготовить частые многозначные слова (значения и примеры) для практики «Многозначные слова». */
@Component({
  selector: 'app-senses-prepare',
  imports: [NgIcon, HlmButtonImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideSplit })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-2 rounded-3xl border p-4 sm:flex-row sm:items-center">
      <div class="min-w-0 flex-1">
        <p class="font-medium">Многозначные слова</p>
        <p class="text-muted-foreground text-sm">
          Значения и примеры для частых многозначных слов (get, run, set, fair…) — из Викисловаря и Tatoeba. Нужны практике «Многозначные слова».
          За раз — 10 слов, это около минуты.
          @if (result(); as r) {
            <span class="text-foreground">Готово для практики: {{ r.ready }}, осталось разобрать: {{ r.remaining }}.</span>
          }
        </p>
      </div>
      <button hlmBtn variant="outline" size="sm" type="button" class="shrink-0 self-start sm:self-center" [disabled]="busy() || result()?.remaining === 0" (click)="prepare()">
        @if (busy()) {
          <hlm-spinner aria-label="Разбираем" />
        } @else {
          <ng-icon name="lucideSplit" />
        }
        {{ result()?.remaining === 0 ? 'Всё разобрано' : 'Разобрать 10 слов' }}
      </button>
    </section>
  `,
})
export class SensesPrepare {
  private readonly api = inject(Api);
  protected readonly busy = signal(false);
  protected readonly result = signal<PrepareSensesResult | null>(null);

  protected async prepare(): Promise<void> {
    this.busy.set(true);
    try {
      const r = await this.api.invoke(adminPrepareSenses, { limit: 10 });
      this.result.set(r);
      toast.success(`Разобрано слов: ${r.processed}`, { description: `Для практики готово: ${r.ready}` });
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось разобрать слова.'));
    } finally {
      this.busy.set(false);
    }
  }
}
