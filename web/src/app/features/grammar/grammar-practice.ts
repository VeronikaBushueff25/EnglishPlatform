import { ChangeDetectionStrategy, Component, HostListener, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucideBookOpen, lucideCheck, lucideRotateCcw, lucideX } from '@ng-icons/lucide';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { getGrammarMix, getGrammarTopicPractice, submitGrammarPractice } from '../../core/api/functions';
import { GrammarQuestionDto } from '../../core/api/models/grammar-question-dto';
import { GrammarTopicProgressDto } from '../../core/api/models/grammar-topic-progress-dto';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { SpeakButton } from '../../shared/pronunciation';
import { PetStore } from '../pet/pet-store';
import { STATUS_CLASSES, STATUS_LABELS, fillPrompt } from './grammar-logic';
import { TopicStrength } from './grammar-pages';

interface Answer {
  question: GrammarQuestionDto;
  picked: number;
  correct: boolean;
}

type State = 'loading' | 'question' | 'done';

/**
 * Тренировка грамматики: /grammar/:slug/practice — по одной теме, /grammar/practice/mix — смешанная. После каждого
 * ответа — правильное предложение и объяснение. Итог сохраняется: от него зависит, когда тема вернётся на повторение.
 * Ошибки можно сразу прорешать ещё раз (это уже не влияет на прогресс).
 */
@Component({
  selector: 'app-grammar-practice',
  imports: [RouterLink, NgIcon, ErrorAlert, SpeakButton, TopicStrength, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideArrowLeft, lucideBookOpen, lucideCheck, lucideRotateCcw, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" [routerLink]="slug() ? ['/grammar', slug()] : ['/grammar']" class="self-start">
        <ng-icon name="lucideArrowLeft" />
        {{ slug() ? 'К правилу' : 'Все темы' }}
      </a>
      <div>
        <h1 class="text-2xl font-semibold tracking-tight">{{ title() }}</h1>
        @if (retrying()) {
          <p class="text-muted-foreground text-sm">Работа над ошибками — на прогресс не влияет.</p>
        }
      </div>

      @if (error(); as message) {
        <app-error-alert [message]="message" />
      } @else if (state() === 'loading') {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Готовим упражнения…</div>
      } @else if (state() === 'done') {
        <section hlmCard class="items-center gap-2 py-6 text-center">
          <p class="text-4xl font-semibold tabular-nums">{{ score() }}%</p>
          <p class="text-muted-foreground">Верно {{ correctCount() }} из {{ answers().length }}</p>
          <p class="px-5 font-medium">{{ verdict() }}</p>
        </section>

        @if (progress().length > 0) {
          <section hlmCard class="gap-2 py-4">
            <h2 class="px-5 font-semibold">Прогресс по темам</h2>
            <ul class="flex flex-col divide-y px-5">
              @for (p of progress(); track p.slug) {
                <li class="flex flex-wrap items-center gap-x-3 gap-y-1 py-2">
                  <a [routerLink]="['/grammar', p.slug]" class="min-w-0 flex-1 hover:underline">{{ titles()[p.slug] ?? p.slug }}</a>
                  <span class="rounded-full px-2 py-0.5 text-xs" [class]="statusClasses[p.status!]">{{ statusLabels[p.status!] }}</span>
                  <app-topic-strength [value]="p.strength" />
                  <span class="text-muted-foreground text-xs">{{ nextReview(p) }}</span>
                </li>
              }
            </ul>
          </section>
        }

        @if (missed().length > 0) {
          <section hlmCard class="gap-3 py-4">
            <h2 class="px-5 font-semibold">Разбор ошибок</h2>
            <ul class="flex flex-col divide-y px-5">
              @for (a of missed(); track $index) {
                <li class="flex flex-col gap-1 py-3 first:pt-0 last:pb-0">
                  <p class="text-muted-foreground text-sm line-through" lang="en">{{ fill(a.question, a.picked) }}</p>
                  <p class="font-medium" lang="en">{{ fill(a.question, num(a.question.correct)) }}</p>
                  @if (a.question.explanation) {
                    <p class="text-muted-foreground text-sm">{{ a.question.explanation }}</p>
                  }
                </li>
              }
            </ul>
          </section>
        }

        <div class="flex flex-col gap-2 sm:flex-row">
          @if (missed().length > 0) {
            <button hlmBtn type="button" class="h-11" (click)="retryMistakes()">
              <ng-icon name="lucideRotateCcw" />
              Прорешать ошибки
            </button>
          }
          <button hlmBtn [variant]="missed().length > 0 ? 'outline' : 'default'" type="button" class="h-11" (click)="load()">Ещё тренировка</button>
          <a hlmBtn variant="ghost" routerLink="/grammar" class="h-11">Все темы</a>
        </div>
      } @else if (current(); as q) {
        <div class="flex items-center gap-3">
          <div class="bg-muted h-2 flex-1 overflow-hidden rounded-full">
            <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="(index() / questions().length) * 100"></div>
          </div>
          <span class="text-muted-foreground text-sm tabular-nums">{{ index() + 1 }} / {{ questions().length }}</span>
        </div>

        <section hlmCard class="gap-5 px-5 py-6">
          @if (!slug()) {
            <span hlmBadge variant="secondary" class="self-center">{{ q.topicTitle }}</span>
          }
          <p class="text-center text-xl leading-relaxed sm:text-2xl" lang="en">
            @if (picked() === null) {
              {{ q.prompt }}
            } @else {
              {{ fill(q, num(q.correct)) }}
            }
          </p>

          <div class="grid gap-2 sm:grid-cols-2" role="group" aria-label="Варианты ответа">
            @for (option of q.options; track $index; let i = $index) {
              <button type="button" class="flex min-h-12 items-center gap-2 rounded-xl border px-4 py-2 text-start transition-colors"
                      [class]="optionClass(q, i)" [disabled]="picked() !== null" (click)="pick(i)" lang="en">
                <span class="text-muted-foreground w-4 shrink-0 text-xs tabular-nums">{{ i + 1 }}</span>
                <span class="flex-1">{{ option }}</span>
                @if (picked() !== null && i === num(q.correct)) {
                  <ng-icon name="lucideCheck" class="text-success shrink-0" />
                } @else if (picked() === i) {
                  <ng-icon name="lucideX" class="text-destructive shrink-0" />
                }
              </button>
            }
          </div>

          @if (picked() !== null) {
            <div class="flex flex-col gap-2 rounded-2xl p-4" [class]="lastCorrect() ? 'bg-emerald-500/10' : 'bg-destructive/10'">
              <p class="flex items-center gap-2 font-medium">
                {{ lastCorrect() ? 'Верно!' : 'Не совсем.' }}
                <app-speak-button [text]="fill(q, num(q.correct))" />
              </p>
              @if (q.explanation) {
                <p class="text-sm">{{ q.explanation }}</p>
              }
              @if (!slug() && !lastCorrect()) {
                <a [routerLink]="['/grammar', q.topicSlug]" class="text-primary flex items-center gap-1 text-sm hover:underline">
                  <ng-icon name="lucideBookOpen" /> Правило: {{ q.topicTitle }}
                </a>
              }
            </div>
            <button hlmBtn type="button" class="h-11 self-end" (click)="next()" autofocus>
              {{ index() + 1 < questions().length ? 'Дальше' : 'Итог' }}
            </button>
          }
        </section>
        <p class="text-muted-foreground hidden text-center text-xs sm:block">Клавиши 1–4 — выбрать ответ, Enter — дальше.</p>
      } @else {
        <p class="text-muted-foreground">Упражнений пока нет.</p>
      }
    </div>
  `,
})
export class GrammarPractice {
  private readonly api = inject(Api);
  private readonly pet = inject(PetStore);

  /** Тема из адреса; без неё — смешанная тренировка. */
  readonly slug = input<string | undefined>(undefined);

  protected readonly state = signal<State>('loading');
  protected readonly error = signal<string | null>(null);
  protected readonly title = signal('Тренировка');
  protected readonly questions = signal<GrammarQuestionDto[]>([]);
  protected readonly index = signal(0);
  protected readonly picked = signal<number | null>(null);
  protected readonly answers = signal<Answer[]>([]);
  protected readonly progress = signal<GrammarTopicProgressDto[]>([]);
  protected readonly retrying = signal(false);

  protected readonly statusLabels = STATUS_LABELS;
  protected readonly statusClasses = STATUS_CLASSES;
  protected readonly num = (v: number | string | null | undefined) => Number(v ?? 0);

  protected readonly current = computed(() => this.questions()[this.index()] ?? null);
  protected readonly lastCorrect = computed(() => this.answers().at(-1)?.correct ?? false);
  protected readonly correctCount = computed(() => this.answers().filter((a) => a.correct).length);
  protected readonly missed = computed(() => this.answers().filter((a) => !a.correct));
  protected readonly score = computed(() => Math.round((this.correctCount() / Math.max(1, this.answers().length)) * 100));
  protected readonly titles = computed(() => Object.fromEntries(this.questions().map((q) => [q.topicSlug, q.topicTitle])));
  protected readonly verdict = computed(() => {
    const s = this.score();
    if (this.retrying()) return s === 100 ? 'Все ошибки исправлены!' : 'Почти — загляните в правило и попробуйте ещё раз.';
    if (s >= 85) return 'Отлично! Тема закрепляется — вернёмся к ней позже, чтобы не забылась.';
    if (s >= 60) return 'Хорошо, но есть что подтянуть. Прорешайте ошибки — и правило уляжется.';
    return 'Стоит перечитать правило и потренироваться ещё — тема вернётся на повторение завтра.';
  });

  private petRewarded = false;

  constructor() {
    effect(() => {
      this.slug();
      untracked(() => void this.load());
    });
  }

  @HostListener('document:keydown', ['$event'])
  protected onKey(event: KeyboardEvent): void {
    if (this.state() !== 'question' || event.ctrlKey || event.metaKey || event.altKey) return;
    const target = event.target as HTMLElement | null;
    if (target && ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName)) return;
    const q = this.current();
    if (!q) return;
    const n = Number(event.key);
    if (this.picked() === null && n >= 1 && n <= q.options.length) {
      event.preventDefault();
      this.pick(n - 1);
    } else if (this.picked() !== null && event.key === 'Enter') {
      event.preventDefault();
      this.next();
    }
  }

  async load(): Promise<void> {
    this.state.set('loading');
    this.error.set(null);
    this.retrying.set(false);
    this.progress.set([]);
    try {
      const slug = this.slug();
      const practice = slug
        ? await this.api.invoke(getGrammarTopicPractice, { slug, count: 10 })
        : await this.api.invoke(getGrammarMix, { count: 12 });
      this.title.set(slug ? practice.title : 'Смешанная тренировка');
      this.begin(practice.questions);
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось загрузить упражнения.'));
    }
  }

  protected pick(i: number): void {
    const q = this.current();
    if (!q || this.picked() !== null) return;
    this.picked.set(i);
    this.answers.update((list) => [...list, { question: q, picked: i, correct: i === this.num(q.correct) }]);
  }

  protected next(): void {
    if (this.index() + 1 < this.questions().length) {
      this.index.update((i) => i + 1);
      this.picked.set(null);
      return;
    }
    this.state.set('done');
    if (!this.retrying()) void this.submit();
  }

  protected retryMistakes(): void {
    const again = this.missed().map((a) => ({ ...a.question, ...shuffleOptions(a.question) }));
    this.begin(again);
    this.retrying.set(true);
  }

  protected fill(q: GrammarQuestionDto, option: number): string {
    return fillPrompt(q.prompt, q.options[option] ?? '');
  }

  protected optionClass(q: GrammarQuestionDto, i: number): string {
    const picked = this.picked();
    if (picked === null) return 'hover:border-primary/50 hover:bg-primary/5';
    if (i === this.num(q.correct)) return 'border-emerald-500 bg-emerald-500/10';
    if (i === picked) return 'border-destructive bg-destructive/10';
    return 'opacity-60';
  }

  protected nextReview(p: GrammarTopicProgressDto): string {
    if (!p.dueAt) return '';
    const days = Math.max(0, Math.round((new Date(p.dueAt).getTime() - Date.now()) / 86_400_000));
    if (days <= 1) return 'повторим завтра';
    return `повторим через ${days} ${daysWord(days)}`;
  }

  private begin(questions: GrammarQuestionDto[]): void {
    this.questions.set(questions);
    this.index.set(0);
    this.picked.set(null);
    this.answers.set([]);
    this.state.set(questions.length > 0 ? 'question' : 'done');
  }

  private async submit(): Promise<void> {
    const byTopic = new Map<string, { correct: number; total: number }>();
    for (const a of this.answers()) {
      const r = byTopic.get(a.question.topicSlug) ?? { correct: 0, total: 0 };
      r.total++;
      if (a.correct) r.correct++;
      byTopic.set(a.question.topicSlug, r);
    }
    const results = [...byTopic.entries()].slice(0, 10).map(([slug, r]) => ({ slug, ...r }));
    if (results.length === 0) return;
    try {
      this.progress.set(await this.api.invoke(submitGrammarPractice, { body: { results } }));
    } catch {
      // Прогресс не сохранился — тренировка всё равно засчитана пользователю на экране; не мешаем ошибкой.
    }
    if (!this.petRewarded) {
      this.petRewarded = true;
      void this.pet.record('Grammar');
    }
  }
}

function shuffleOptions(q: GrammarQuestionDto): Pick<GrammarQuestionDto, 'options' | 'correct'> {
  const answer = q.options[Number(q.correct)];
  const options = [...q.options].sort(() => Math.random() - 0.5);
  return { options, correct: options.indexOf(answer) };
}

function daysWord(n: number): string {
  const mod10 = n % 10;
  const mod100 = n % 100;
  if (mod10 === 1 && mod100 !== 11) return 'день';
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return 'дня';
  return 'дней';
}
