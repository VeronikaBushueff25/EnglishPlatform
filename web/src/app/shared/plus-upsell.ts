import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { HlmButtonImports } from '@spartan-ng/helm/button';

/** «Это в Plus»: вместо ошибки, когда закончился бесплатный лимит или функция только для подписчиков. */
@Component({
  selector: 'app-plus-upsell',
  imports: [RouterLink, HlmButtonImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-2 rounded-3xl border border-violet-300 bg-violet-50 p-4 sm:flex-row sm:items-center dark:border-violet-400/40 dark:bg-violet-400/10" role="status">
      <div class="min-w-0 flex-1">
        <p class="font-medium"><span class="text-violet-600 dark:text-violet-300" aria-hidden="true">✦</span> {{ title() }}</p>
        <p class="text-muted-foreground mt-0.5 text-sm">{{ message() }}</p>
      </div>
      <a hlmBtn size="sm" routerLink="/plus" class="shrink-0 self-start sm:self-center">Что в Plus</a>
    </section>
  `,
})
export class PlusUpsell {
  readonly message = input.required<string>();
  readonly title = input('Это в Owlish Plus');
}
