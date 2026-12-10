import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, linkedSignal, output, resource, signal } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideSearch, lucideTags, lucideX } from '@ng-icons/lucide';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { suggestTopics } from '../../core/api/functions';
import { plural } from './vocabulary-labels';

const DEBOUNCE_MS = 250;

/** Выбранная тема: из подсказки (<c>slug</c>) или своя, по тексту (<c>query</c>). */
export interface TopicChoice {
  slug: string | null;
  query: string | null;
  name: string;
  categoryId: string | null;
  count: number;
  canLoad: boolean;
}

interface TopicOption {
  key: string;
  label: string;
  hint: string;
  choice: TopicChoice;
}

/**
 * Поле «Тема»: подсказывает темы по мере ввода (животные, маникюр, кухня…), а если подходящей нет — предлагает найти
 * слова по своему запросу. Выбор уходит наружу, слова подгружает страница словаря.
 */
@Component({
  selector: 'app-topic-picker',
  imports: [NgIcon, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideSearch, lucideTags, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="relative">
      <ng-icon name="lucideTags" class="text-muted-foreground pointer-events-none absolute start-3.5 top-1/2 -translate-y-1/2" />
      <input
        hlmInput
        type="text"
        role="combobox"
        aria-autocomplete="list"
        aria-controls="topic-options"
        aria-label="Тема"
        autocomplete="off"
        class="h-11 w-full ps-10 pe-10"
        placeholder="Тема: животные, маникюр, кухня…"
        [attr.aria-expanded]="open()"
        [attr.aria-activedescendant]="open() && options().length > 0 ? 'topic-option-' + active() : null"
        [value]="text()"
        (input)="onInput($any($event.target).value)"
        (focus)="show()"
        (click)="show()"
        (blur)="hide()"
        (keydown)="onKey($event)"
      />
      @if (text()) {
        <button type="button" class="text-muted-foreground hover:text-foreground absolute end-2 top-1/2 flex size-8 -translate-y-1/2 items-center justify-center rounded-full"
                aria-label="Убрать тему" (click)="clear()">
          <ng-icon name="lucideX" />
        </button>
      }

      @if (open()) {
        <ul id="topic-options" role="listbox" aria-label="Темы"
            class="bg-popover text-popover-foreground absolute z-30 mt-1 max-h-80 w-full overflow-auto rounded-xl border p-1 shadow-lg">
          @if (!query().trim()) {
            <li class="text-muted-foreground px-3 pt-1 pb-0.5 text-xs" role="presentation">Популярные темы</li>
          }
          @for (option of options(); track option.key; let i = $index) {
            <li [id]="'topic-option-' + i" role="option" [attr.aria-selected]="i === active()"
                class="flex cursor-pointer items-center justify-between gap-3 rounded-lg px-3 py-2 text-sm"
                [class.bg-accent]="i === active()"
                (mousedown)="$event.preventDefault()" (click)="choose(option.choice)" (mouseenter)="active.set(i)">
              <span class="flex min-w-0 items-center gap-2">
                @if (!option.choice.slug) {
                  <ng-icon name="lucideSearch" class="text-primary shrink-0" />
                }
                <span class="truncate">{{ option.label }}</span>
              </span>
              @if (option.hint) {
                <span class="text-muted-foreground shrink-0 text-xs">{{ option.hint }}</span>
              }
            </li>
          }
          @if (suggestions.isLoading()) {
            <li class="text-muted-foreground flex items-center gap-2 px-3 py-2 text-sm" role="presentation"><hlm-spinner class="size-4" aria-hidden="true" /> Ищем темы…</li>
          } @else if (options().length === 0) {
            <li class="text-muted-foreground px-3 py-2 text-sm" role="presentation">Напишите тему — например, «животные» или «маникюр»</li>
          }
        </ul>
      }
    </div>
  `,
})
export class TopicPicker {
  private readonly api = inject(Api);

  /** Название выбранной темы — показывается в поле. */
  readonly current = input<string | null>(null);
  readonly picked = output<TopicChoice>();
  readonly cleared = output<void>();

  protected readonly text = linkedSignal(() => this.current() ?? '');
  /** Текст для запроса подсказок — после паузы в наборе. */
  protected readonly query = signal('');
  protected readonly open = signal(false);
  protected readonly active = signal(0);

  protected readonly suggestions = resource({
    params: () => (this.open() ? { search: this.query().trim() || undefined } : undefined),
    loader: ({ params }) => this.api.invoke(suggestTopics, params),
  });

  protected readonly options = computed<TopicOption[]>(() => {
    const list = this.suggestions.value() ?? [];
    const options: TopicOption[] = list.map((t) => {
      const count = Number(t.lexemeCount);
      return {
        key: t.slug,
        label: t.name,
        hint: count > 0 ? `${count} ${plural(count)}` : t.canLoad ? 'из словаря' : '',
        choice: { slug: t.slug, query: null, name: t.name, categoryId: t.categoryId, count, canLoad: t.canLoad },
      };
    });
    const typed = this.query().trim();
    const exact = list.some((t) => t.name.toLowerCase() === typed.toLowerCase());
    if (typed.length >= 2 && !exact && typed !== (this.current() ?? '')) {
      options.push({
        key: '__query',
        label: `Найти слова по теме «${typed}»`,
        hint: '',
        choice: { slug: null, query: typed, name: typed, categoryId: null, count: 0, canLoad: true },
      });
    }
    return options;
  });

  private timer: ReturnType<typeof setTimeout> | undefined;
  private hideTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      clearTimeout(this.hideTimer);
    });
  }

  protected onInput(value: string): void {
    this.text.set(value);
    this.open.set(true);
    this.active.set(0);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.query.set(value), DEBOUNCE_MS);
  }

  protected show(): void {
    clearTimeout(this.hideTimer);
    // Выбранную тему в поле не считаем запросом: при открытии показываем все популярные.
    if (this.text() === (this.current() ?? '')) {
      this.query.set('');
    }
    this.open.set(true);
  }

  protected hide(): void {
    this.hideTimer = setTimeout(() => {
      this.open.set(false);
      if (!this.text().trim() && this.current()) {
        this.clear();
      } else {
        this.text.set(this.current() ?? this.text());
      }
    }, 150);
  }

  protected onKey(event: KeyboardEvent): void {
    const count = this.options().length;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.open.set(true);
        this.active.update((i) => (count ? (i + 1) % count : 0));
        break;
      case 'ArrowUp':
        event.preventDefault();
        this.active.update((i) => (count ? (i - 1 + count) % count : 0));
        break;
      case 'Enter': {
        const option = this.options()[this.active()];
        if (this.open() && option) {
          event.preventDefault();
          this.choose(option.choice);
        }
        break;
      }
      case 'Escape':
        this.open.set(false);
        break;
    }
  }

  protected choose(choice: TopicChoice): void {
    clearTimeout(this.timer);
    this.open.set(false);
    this.text.set(choice.name);
    this.query.set(choice.name);
    this.picked.emit(choice);
  }

  protected clear(): void {
    clearTimeout(this.timer);
    this.text.set('');
    this.query.set('');
    this.cleared.emit();
  }
}
