import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucideCheck, lucideDumbbell, lucideShuffle, lucideSparkles, lucideX } from '@ng-icons/lucide';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { getGrammarOverview, getGrammarTopic, getGrammarTopicProgress } from '../../core/api/functions';
import { GrammarTopicProgressDto } from '../../core/api/models/grammar-topic-progress-dto';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { SpeakButton } from '../../shared/pronunciation';
import { paragraphs } from '../../shared/text';
import { STATUS_CLASSES, STATUS_LABELS, groupBySection, topicsWord } from './grammar-logic';

const LEVEL_FILTERS = ['A1', 'A2', 'B1', 'B2'];

const num = (v: number | string | null | undefined): number => Number(v ?? 0);

/** Полоска «силы» темы: сколько раз подряд она далась хорошо (0–5). */
@Component({
  selector: 'app-topic-strength',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="flex gap-0.5" [attr.aria-label]="'Закреплено на ' + value() + ' из 5'" role="img">
      @for (i of steps; track i) {
        <span class="h-1.5 w-3 rounded-full" [class]="i < value() ? 'bg-emerald-500' : 'bg-muted'"></span>
      }
    </span>
  `,
})
export class TopicStrength {
  readonly value = input(0, { transform: num });
  protected readonly steps = [0, 1, 2, 3, 4];
}

/** Список тем (/grammar): прогресс, рекомендации «что потренировать», разделы и фильтр по уровню. */
@Component({
  selector: 'app-grammar-list',
  imports: [RouterLink, NgIcon, ErrorAlert, TopicStrength, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideShuffle, lucideSparkles })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <div>
        <h1 class="text-2xl font-semibold tracking-tight">Грамматика</h1>
        <p class="text-muted-foreground text-sm">
          Короткие правила с примерами и тренировкой. Темы, которые даются хуже, возвращаются на повторение — как раз
          тогда, когда правило начинает забываться.
        </p>
      </div>

      @if (overview.error()) {
        <app-error-alert message="Не удалось загрузить темы." />
      } @else if (overview.hasValue()) {
        @let o = overview.value();

        <section hlmCard class="gap-3 py-4">
          <div class="flex flex-wrap items-center gap-x-4 gap-y-1 px-5">
            <p class="text-sm">
              <span class="font-medium tabular-nums">Усвоено {{ o.mastered }} из {{ o.total }} {{ topicsWord(num(o.total)) }}</span>
              @if (num(o.due) > 0) {
                · <span class="text-amber-700 dark:text-amber-300">пора повторить: {{ o.due }}</span>
              }
            </p>
            <p class="text-muted-foreground text-sm">
              Ваш уровень: {{ o.level }}
              @if (!o.levelFromTest) {
                · <a routerLink="/placement" class="text-primary hover:underline">пройти тест уровня</a>
              }
            </p>
          </div>
          <div class="bg-muted mx-5 h-2 overflow-hidden rounded-full">
            <div class="h-full rounded-full bg-emerald-500 transition-all" [style.width.%]="masteredShare()"></div>
          </div>
        </section>

        @if (o.recommended.length > 0) {
          <section class="flex flex-col gap-2">
            <h2 class="flex items-center gap-2 font-semibold"><ng-icon name="lucideSparkles" class="text-primary" /> Потренируйте сейчас</h2>
            <ul class="grid gap-2 sm:grid-cols-3">
              @for (r of o.recommended; track r.slug) {
                <li>
                  <a hlmCard [routerLink]="['/grammar', r.slug, 'practice']" class="hover:border-primary/40 h-full gap-1 py-4 transition-colors">
                    <div class="flex items-start gap-2 px-4">
                      <h3 class="flex-1 leading-snug font-medium">{{ r.title }}</h3>
                      @if (r.level) {
                        <span hlmBadge variant="secondary">{{ r.level }}</span>
                      }
                    </div>
                    <p class="text-muted-foreground px-4 text-sm">{{ r.reason }}</p>
                  </a>
                </li>
              }
            </ul>
            <a hlmBtn routerLink="/grammar/practice/mix" class="h-11 self-start">
              <ng-icon name="lucideShuffle" />
              Смешанная тренировка
            </a>
            <p class="text-muted-foreground -mt-1 text-xs">Вопросы из нескольких тем вперемешку: правило приходится вспоминать, а не угадывать по шаблону.</p>
          </section>
        }

        <div class="flex flex-wrap items-center gap-1.5" role="radiogroup" aria-label="Уровень">
          @for (l of levelFilters; track l) {
            <button type="button" role="radio" class="rounded-full border px-3 py-1 text-sm tabular-nums transition-colors"
                    [attr.aria-checked]="level() === l"
                    [class]="level() === l ? 'bg-primary text-primary-foreground border-primary' : 'hover:border-primary/50'"
                    (click)="level.set(l)">{{ l || 'Все уровни' }}</button>
          }
        </div>

        @for (section of sections(); track section.name) {
          <section class="flex flex-col gap-2">
            <h2 class="flex items-baseline gap-2 font-semibold">
              {{ section.name }}
              <span class="text-muted-foreground text-xs font-normal tabular-nums">усвоено {{ section.mastered }} из {{ section.topics.length }}</span>
            </h2>
            <ul class="flex flex-col gap-2">
              @for (topic of section.topics; track topic.id) {
                <li>
                  <a hlmCard [routerLink]="['/grammar', topic.slug]" class="hover:border-primary/40 gap-1.5 py-4 transition-colors">
                    <div class="flex items-center gap-2 px-5">
                      <h3 class="flex-1 font-medium">{{ topic.title }}</h3>
                      @if (topic.level) {
                        <span hlmBadge variant="secondary">{{ topic.level }}</span>
                      }
                    </div>
                    <p class="text-muted-foreground line-clamp-2 px-5 text-sm">{{ topic.summary }}</p>
                    <div class="flex flex-wrap items-center gap-3 px-5 text-xs">
                      <span class="rounded-full px-2 py-0.5" [class]="statusClasses[topic.progress.status!]">{{ statusLabels[topic.progress.status!] }}</span>
                      @if (topic.progress.status !== 'New') {
                        <app-topic-strength [value]="topic.progress.strength" />
                        <span class="text-muted-foreground tabular-nums">последний результат {{ topic.progress.lastScore }}%</span>
                      }
                    </div>
                  </a>
                </li>
              }
            </ul>
          </section>
        } @empty {
          <p class="text-muted-foreground text-sm">Тем этого уровня пока нет.</p>
        }
      } @else {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      }
    </div>
  `,
})
export class GrammarList {
  private readonly api = inject(Api);
  protected readonly overview = resource({ loader: () => this.api.invoke(getGrammarOverview) });
  protected readonly level = signal('');
  protected readonly levelFilters = ['', ...LEVEL_FILTERS];
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly statusClasses = STATUS_CLASSES;
  protected readonly topicsWord = topicsWord;
  protected readonly num = num;

  protected readonly masteredShare = computed(() => {
    const o = this.overview.value();
    return o ? (num(o.mastered) / Math.max(1, num(o.total))) * 100 : 0;
  });

  protected readonly sections = computed(() => {
    const topics = this.overview.value()?.topics ?? [];
    const level = this.level();
    return groupBySection(level ? topics.filter((t) => t.level === level) : topics);
  });
}

/** Тема (/grammar/:slug): правило, подробности, примеры (неверные — зачёркнуты), прогресс и тренировка. */
@Component({
  selector: 'app-grammar-topic',
  imports: [NgTemplateOutlet, RouterLink, NgIcon, ErrorAlert, SpeakButton, TopicStrength, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideArrowLeft, lucideCheck, lucideDumbbell, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" routerLink="/grammar" class="self-start">
        <ng-icon name="lucideArrowLeft" />
        Все темы
      </a>

      @if (loadError(); as message) {
        <app-error-alert [message]="message" />
      } @else if (topic.hasValue()) {
        @let t = topic.value();
        <article hlmCard>
          <div hlmCardHeader>
            <div class="flex items-start gap-2">
              <h1 hlmCardTitle class="flex-1 text-2xl">{{ t.title }}</h1>
              @if (t.level) {
                <span hlmBadge variant="secondary">{{ t.level }}</span>
              }
            </div>
            @if (t.section) {
              <p class="text-muted-foreground text-sm">{{ t.section }}</p>
            }
          </div>
          <div hlmCardContent class="flex flex-col gap-4">
            <p class="bg-primary/5 border-primary/20 rounded-2xl border p-4 font-medium">{{ t.summary }}</p>

            @for (p of body(); track $index) {
              <p class="leading-relaxed">{{ p }}</p>
            }

            @if (t.examples.length > 0) {
              <div>
                <h2 class="text-muted-foreground mb-2 text-sm font-medium">Примеры</h2>
                <ul class="flex flex-col gap-2">
                  @for (example of t.examples; track $index) {
                    <li class="flex items-start gap-2 rounded-xl border p-3" [class.border-destructive/30]="example.isWrong">
                      @if (example.isWrong) {
                        <ng-icon name="lucideX" class="text-destructive mt-1 shrink-0" aria-label="Так нельзя" />
                      } @else {
                        <ng-icon name="lucideCheck" class="text-success mt-1 shrink-0" aria-label="Правильно" />
                      }
                      <div class="min-w-0 flex-1">
                        <p lang="en" [class.line-through]="example.isWrong" [class.text-muted-foreground]="example.isWrong">{{ example.text }}</p>
                        @if (example.translation) {
                          <p translate="no" class="text-muted-foreground text-sm">{{ example.translation }}</p>
                        }
                      </div>
                      @if (!example.isWrong) {
                        <app-speak-button [text]="example.text" />
                      }
                    </li>
                  }
                </ul>
              </div>
            }

            @if (t.exercises.length > 0) {
              <ng-container *ngTemplateOutlet="practiceBox" />
            }
          </div>
        </article>

        <ng-template #practiceBox>
          <div class="bg-primary/5 flex flex-col gap-3 rounded-2xl p-4 sm:flex-row sm:items-center">
            <div class="min-w-0 flex-1 text-sm">
              @let p = progress();
              @if (!p || p.status === 'New') {
                <p class="font-medium">Проверьте себя: {{ t.exercises.length }} упражнений с объяснениями.</p>
              } @else {
                <p class="flex flex-wrap items-center gap-2 font-medium">
                  {{ statusText(p) }}
                  <app-topic-strength [value]="p.strength" />
                </p>
                <p class="text-muted-foreground">Последний результат {{ p.lastScore }}%, лучший {{ p.bestScore }}%.</p>
              }
            </div>
            <a hlmBtn [routerLink]="['/grammar', t.slug, 'practice']" class="h-11">
              <ng-icon name="lucideDumbbell" />
              Тренироваться
            </a>
          </div>
        </ng-template>
      } @else {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      }
    </div>
  `,
})
export class GrammarTopicPage {
  private readonly api = inject(Api);
  readonly slug = input.required<string>();

  protected readonly topic = resource({
    params: () => ({ slug: this.slug() }),
    loader: ({ params }) => this.api.invoke(getGrammarTopic, params),
  });
  private readonly progressResource = resource({
    params: () => ({ slug: this.slug() }),
    loader: ({ params }) => this.api.invoke(getGrammarTopicProgress, params),
  });
  protected readonly progress = computed(() => (this.progressResource.hasValue() ? this.progressResource.value() : null));
  protected readonly body = computed(() => paragraphs(this.topic.value()?.body));
  protected readonly loadError = computed(() =>
    this.topic.error() ? problemMessage(this.topic.error(), 'Не удалось загрузить тему.') : null,
  );

  protected statusText(p: GrammarTopicProgressDto): string {
    switch (p.status) {
      case 'Mastered':
        return 'Тема усвоена';
      case 'Due':
        return 'Пора повторить';
      default:
        return 'Тема в работе';
    }
  }
}
