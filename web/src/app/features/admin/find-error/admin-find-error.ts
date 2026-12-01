import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucidePlay, lucidePlus } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmCheckboxImports } from '@spartan-ng/helm/checkbox';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { HlmTextareaImports } from '@spartan-ng/helm/textarea';
import { startWith } from 'rxjs';
import { Api } from '../../../core/api/api';
import { adminCreateErrorSentence } from '../../../core/api/fn/admin-grammar/admin-create-error-sentence';
import { adminDeleteErrorSentence } from '../../../core/api/fn/admin-grammar/admin-delete-error-sentence';
import { adminErrorSentenceCategories } from '../../../core/api/fn/admin-grammar/admin-error-sentence-categories';
import { adminErrorSentenceLevels } from '../../../core/api/fn/admin-grammar/admin-error-sentence-levels';
import { adminGetErrorSentence } from '../../../core/api/fn/admin-grammar/admin-get-error-sentence';
import { adminListErrorSentences } from '../../../core/api/fn/admin-grammar/admin-list-error-sentences';
import { adminUpdateErrorSentence } from '../../../core/api/fn/admin-grammar/admin-update-error-sentence';
import { listGrammarTopics } from '../../../core/api/fn/grammar/list-grammar-topics';
import { ErrorSentenceDto } from '../../../core/api/models/error-sentence-dto';
import { problemMessage } from '../../../core/http/problem';
import { ConfirmDelete } from '../../../shared/confirm-delete';
import { ErrorAlert } from '../../../shared/error-alert';
import { Pager } from '../../../shared/pager';
import { errorProblem, locateError, tokens } from '../../practice/find-error-logic';
import { AdminNav } from '../admin-nav';

const PAGE_SIZE = 30;
const LEVELS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];

/** Банк «Найди ошибку» (/admin/find-error): сколько заданий на каждом уровне, фильтр по уровню и поиск. */
@Component({
  selector: 'app-admin-find-error',
  imports: [FormsModule, RouterLink, NgIcon, AdminNav, ErrorAlert, Pager, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons({ lucidePlay, lucidePlus })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-admin-nav />

      <div class="flex flex-wrap items-center justify-between gap-2">
        <h1 class="text-2xl font-semibold tracking-tight">Найди ошибку</h1>
        <div class="flex gap-2">
          <a hlmBtn size="sm" variant="ghost" routerLink="/practice/find-error"><ng-icon name="lucidePlay" /> Сыграть</a>
          <a hlmBtn size="sm" routerLink="/admin/find-error/new"><ng-icon name="lucidePlus" /> Новое задание</a>
        </div>
      </div>
      <p class="text-muted-foreground -mt-2 text-sm">
        В раунде 10 предложений: 6 уровня игрока, остальные на ступень ниже и выше. Чтобы задания не повторялись часто,
        на каждом уровне нужно хотя бы 30.
      </p>

      <!-- Уровни: сколько заданий, нажать — фильтр -->
      <div class="grid grid-cols-3 gap-2 sm:grid-cols-7">
        <button type="button" class="rounded-2xl border p-2 text-center transition-colors" [class]="!level() ? 'border-primary bg-primary/5' : 'hover:border-primary/40'" (click)="level.set('')">
          <span class="block text-xs text-muted-foreground">Все</span>
          <span class="block text-lg font-semibold tabular-nums">{{ totalAll() }}</span>
        </button>
        @for (c of counts.value() ?? []; track c.level) {
          <button type="button" class="rounded-2xl border p-2 text-center transition-colors" [class]="level() === c.level ? 'border-primary bg-primary/5' : 'hover:border-primary/40'" (click)="level.set(c.level)">
            <span class="block text-xs text-muted-foreground">{{ c.level }}</span>
            <span class="block text-lg font-semibold tabular-nums" [class.text-destructive]="+c.active < 10">{{ c.active }}</span>
            @if (+c.count > +c.active) {
              <span class="block text-[11px] text-muted-foreground">+{{ +c.count - +c.active }} выкл.</span>
            }
          </button>
        }
      </div>

      <input hlmInput type="search" class="h-10" placeholder="Поиск по предложению или теме" aria-label="Поиск"
             [ngModel]="search()" (ngModelChange)="search.set($event)" />

      @if (sentences.error()) {
        <app-error-alert message="Не удалось загрузить задания." />
      }

      <ul class="flex flex-col gap-2 transition-opacity" [class.opacity-60]="sentences.isLoading()">
        @for (s of sentences.value()?.items ?? []; track s.id) {
          <li>
            <a hlmCard [routerLink]="['/admin/find-error', s.id]" class="hover:border-primary/40 gap-1 py-4 transition-colors" [class.opacity-60]="!s.isActive">
              <div class="flex flex-wrap items-center gap-1.5 px-5">
                <span hlmBadge variant="secondary">{{ s.level }}</span>
                <span hlmBadge variant="outline">{{ s.category }}</span>
                @if (!s.isActive) {
                  <span hlmBadge variant="outline" class="border-dashed">выключено</span>
                }
              </div>
              <p class="px-5 font-medium" lang="en">
                @for (t of s.tokens; track $index; let i = $index) {
                  <span [class]="i >= +s.errorStart && i < +s.errorStart + +s.errorLength ? 'text-destructive underline decoration-wavy' : ''">{{ t }} </span>
                }
              </p>
              <p class="text-muted-foreground px-5 text-sm" lang="en">→ {{ s.correct }}</p>
            </a>
          </li>
        } @empty {
          @if (!sentences.isLoading()) {
            <li class="text-muted-foreground py-6 text-center">Заданий нет.</li>
          }
        }
      </ul>
      <app-pager [(page)]="page" [totalPages]="totalPages()" [disabled]="sentences.isLoading()" />
    </div>
  `,
})
export class AdminFindError {
  private readonly api = inject(Api);

  protected readonly level = signal('');
  protected readonly search = signal('');
  protected readonly page = linkedSignal({ source: () => [this.level(), this.search()], computation: () => 1 });

  protected readonly counts = resource({ loader: () => this.api.invoke(adminErrorSentenceLevels) });
  protected readonly totalAll = computed(() => (this.counts.value() ?? []).reduce((sum, c) => sum + Number(c.active), 0));
  protected readonly sentences = resource({
    params: () => ({ level: this.level() || undefined, search: this.search().trim() || undefined, page: this.page(), pageSize: PAGE_SIZE }),
    loader: ({ params }) => this.api.invoke(adminListErrorSentences, params),
  });
  protected readonly totalPages = computed(() => Math.max(1, Math.ceil(Number(this.sentences.value()?.totalCount ?? 0) / PAGE_SIZE)));
}

/** Задание: создание (/admin/find-error/new) и правка (/admin/find-error/:id), с предпросмотром — где ошибка. */
@Component({
  selector: 'app-admin-find-error-form',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    ConfirmDelete,
    ErrorAlert,
    HlmButtonImports,
    HlmCardImports,
    HlmCheckboxImports,
    HlmFieldImports,
    HlmInputImports,
    HlmNativeSelectImports,
    HlmSpinnerImports,
    HlmTextareaImports,
  ],
  providers: [provideIcons({ lucideArrowLeft })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" routerLink="/admin/find-error" class="self-start">
        <ng-icon name="lucideArrowLeft" />
        Найди ошибку
      </a>

      @if (sentence.error()) {
        <app-error-alert message="Не удалось загрузить задание." />
      } @else if (isNew() || sentence.hasValue()) {
        <section hlmCard>
          <div hlmCardHeader>
            <h1 hlmCardTitle class="text-xl">{{ isNew() ? 'Новое задание' : 'Задание' }}</h1>
          </div>
          <div hlmCardContent>
            <form [formGroup]="form" (ngSubmit)="save()" novalidate>
              <div hlmFieldGroup>
                <div class="grid grid-cols-2 gap-4">
                  <div hlmField>
                    <label hlmFieldLabel for="level">Уровень</label>
                    <hlm-native-select selectId="level" formControlName="level" selectClass="h-11" class="w-full">
                      @for (l of levels; track l) {
                        <option [value]="l">{{ l }}</option>
                      }
                    </hlm-native-select>
                  </div>
                  <div hlmField>
                    <label hlmFieldLabel for="category">Тема ошибки</label>
                    <input hlmInput id="category" formControlName="category" class="h-11" autocomplete="off" list="find-error-categories" placeholder="Present Simple" />
                    <datalist id="find-error-categories">
                      @for (c of categories.value() ?? []; track c) {
                        <option [value]="c"></option>
                      }
                    </datalist>
                    <hlm-field-error>Укажите тему — её покажет подсказка</hlm-field-error>
                  </div>
                </div>

                <div hlmField>
                  <label hlmFieldLabel for="wrong">Предложение с ошибкой</label>
                  <input hlmInput id="wrong" formControlName="wrong" class="h-11" autocomplete="off" lang="en" placeholder="She don't like coffee." />
                  <hlm-field-error>Введите предложение</hlm-field-error>
                </div>
                <div hlmField>
                  <label hlmFieldLabel for="correct">Как правильно</label>
                  <input hlmInput id="correct" formControlName="correct" class="h-11" autocomplete="off" lang="en" placeholder="She doesn't like coffee." />
                  <p hlmFieldDescription>Ошибка — одно слово (или 2–3 подряд), которые отличаются. Слово можно заменить или убрать, но не только добавить.</p>
                </div>

                <!-- Предпросмотр -->
                @if (preview(); as p) {
                  @if (p.problem) {
                    <p class="text-destructive rounded-2xl border border-destructive/30 p-3 text-sm">{{ p.problem }}</p>
                  } @else if (p.tokens.length) {
                    <div class="bg-muted/50 rounded-2xl p-3 text-sm">
                      <p class="text-muted-foreground mb-1 text-xs">Так увидит игрок — ошибка подчёркнута:</p>
                      <p class="text-base" lang="en">
                        @for (t of p.tokens; track $index; let i = $index) {
                          <span [class]="p.inError(i) ? 'text-destructive font-semibold underline decoration-wavy' : ''">{{ t }} </span>
                        }
                      </p>
                      <p class="mt-1">Исправление: <b lang="en">{{ p.fix || '(убрать слово)' }}</b></p>
                    </div>
                  }
                }

                <div hlmField>
                  <label hlmFieldLabel for="explanation">Объяснение</label>
                  <textarea hlmTextarea id="explanation" formControlName="explanation" rows="2" placeholder="С he/she/it отрицание строится через doesn't."></textarea>
                  <p hlmFieldDescription>Одно-два предложения: почему так нельзя. Показывается после ответа.</p>
                  <hlm-field-error>Коротко объясните ошибку</hlm-field-error>
                </div>

                <div hlmField>
                  <label hlmFieldLabel for="topic">Правило (необязательно)</label>
                  <hlm-native-select selectId="topic" formControlName="topicSlug" selectClass="h-11" class="w-full">
                    <option value="">— без ссылки —</option>
                    @for (t of topics.value() ?? []; track t.slug) {
                      <option [value]="t.slug">{{ t.title }}</option>
                    }
                  </hlm-native-select>
                </div>

                <label class="flex items-center gap-3 text-sm">
                  <hlm-checkbox [checked]="form.controls.isActive.value" (checkedChange)="form.controls.isActive.setValue($event); form.markAsDirty()" />
                  Задание участвует в игре
                </label>

                @if (error(); as message) {
                  <app-error-alert [message]="message" />
                }

                <div class="flex flex-col-reverse gap-2 sm:flex-row sm:justify-between">
                  @if (!isNew()) {
                    <app-confirm-delete label="Удалить задание" title="Удалить задание?" description="Оно пропадёт из игры у всех." (confirmed)="remove()" />
                  }
                  <button hlmBtn type="submit" class="h-11 w-full sm:ms-auto sm:w-auto" [disabled]="saving() || (!isNew() && form.pristine)">
                    @if (saving()) {
                      <hlm-spinner aria-label="Сохраняем" />
                    }
                    {{ isNew() ? 'Добавить' : 'Сохранить' }}
                  </button>
                </div>
              </div>
            </form>
          </div>
        </section>
      } @else {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      }
    </div>
  `,
})
export class AdminFindErrorForm {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);

  readonly id = input<string | undefined>(undefined);
  protected readonly isNew = computed(() => !this.id());
  protected readonly levels = LEVELS;

  protected readonly sentence = resource({
    params: () => (this.id() ? { id: this.id()! } : undefined),
    loader: ({ params }) => this.api.invoke(adminGetErrorSentence, params),
  });
  protected readonly topics = resource({ loader: () => this.api.invoke(listGrammarTopics) });
  protected readonly categories = resource({ loader: () => this.api.invoke(adminErrorSentenceCategories) });

  protected readonly form = this.fb.group({
    level: ['A2'],
    category: ['', [Validators.required, Validators.maxLength(64)]],
    wrong: ['', [Validators.required, Validators.maxLength(300)]],
    correct: ['', [Validators.required, Validators.maxLength(300)]],
    explanation: ['', [Validators.required, Validators.maxLength(500)]],
    topicSlug: [''],
    isActive: [true],
  });
  private readonly values = toSignal(this.form.valueChanges.pipe(startWith(this.form.getRawValue())));
  protected readonly preview = computed(() => {
    const v = this.values();
    const wrong = v?.wrong ?? '';
    const correct = v?.correct ?? '';
    if (!wrong.trim() || !correct.trim()) return null;
    const span = locateError(wrong, correct);
    return {
      problem: errorProblem(wrong, correct),
      tokens: tokens(wrong),
      fix: span?.fix ?? '',
      inError: (i: number) => !!span && i >= span.start && i < span.start + span.length,
    };
  });
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (this.sentence.hasValue()) this.fill(this.sentence.value());
    });
  }

  protected async save(): Promise<void> {
    this.form.markAllAsTouched();
    const v = this.form.getRawValue();
    const problem = errorProblem(v.wrong, v.correct);
    if (this.form.invalid || problem) {
      this.error.set(problem ?? 'Заполните все поля.');
      return;
    }
    const body = { ...v, topicSlug: v.topicSlug || null };
    this.saving.set(true);
    this.error.set(null);
    try {
      if (this.isNew()) {
        const created = await this.api.invoke(adminCreateErrorSentence, { body });
        toast.success('Задание добавлено');
        await this.router.navigate(['/admin/find-error', created.id], { replaceUrl: true });
      } else {
        this.sentence.set(await this.api.invoke(adminUpdateErrorSentence, { id: this.id()!, body }));
        toast.success('Сохранено');
      }
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось сохранить задание.'));
    } finally {
      this.saving.set(false);
    }
  }

  protected async remove(): Promise<void> {
    try {
      await this.api.invoke(adminDeleteErrorSentence, { id: this.id()! });
      toast.success('Задание удалено');
      await this.router.navigate(['/admin/find-error']);
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось удалить задание.'));
    }
  }

  private fill(s: ErrorSentenceDto): void {
    this.form.patchValue({
      level: s.level,
      category: s.category,
      wrong: s.wrong,
      correct: s.correct,
      explanation: s.explanation,
      topicSlug: s.topicSlug ?? '',
      isActive: s.isActive,
    });
    this.form.markAsPristine();
  }
}
