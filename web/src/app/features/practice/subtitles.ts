import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucideBookOpenText, lucideCheck, lucideClapperboard, lucideClipboardPaste, lucideFileUp, lucidePlus, lucideRotateCcw } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmCheckboxImports } from '@spartan-ng/helm/checkbox';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { HlmTextareaImports } from '@spartan-ng/helm/textarea';
import { Api } from '../../core/api/api';
import { getLearningPlan } from '../../core/api/fn/placement/get-learning-plan';
import { addSubtitleWords } from '../../core/api/fn/practice/add-subtitle-words';
import { analyzeSubtitles } from '../../core/api/fn/practice/analyze-subtitles';
import { getPlusLimits } from '../../core/api/fn/plus/get-plus-limits';
import { QuotaDto } from '../../core/api/models/quota-dto';
import { CefrLevel } from '../../core/api/models/cefr-level';
import { SubtitleAnalysisDto } from '../../core/api/models/subtitle-analysis-dto';
import { SubtitleWordDto } from '../../core/api/models/subtitle-word-dto';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { PlusStatus, isPlusRequired } from '../../shared/plus-status';
import { PlusUpsell } from '../../shared/plus-upsell';
import { SpeakButton } from '../../shared/pronunciation';
import { CEFR_LEVELS, plural } from '../dictionary/vocabulary-labels';
import { Reader } from '../reading/reader';
import { exampleParts } from './subtitles-logic';

/** Фильм в .srt — 60–150 КБ; сервер принимает до 1 МБ текста. */
const MAX_FILE_BYTES = 1_000_000;
/** Сервер добавляет не больше 20 слов за запрос: слова не из базы ищутся во внешнем словаре. */
const ADD_CHUNK = 20;
const PAGE = 30;

/**
 * Субтитры (/practice/subtitles): загрузил серию или фильм — увидел, какую долю слов понимаешь, и список слов,
 * которые стоит выучить, чтобы понимать 90–95%. Выбранные слова — в личный словарь, реплика сохраняется как контекст.
 * Файл никуда не сохраняется: сервер только разбирает текст.
 */
@Component({
  selector: 'app-subtitles',
  imports: [FormsModule, RouterLink, NgIcon, Reader, SpeakButton, ErrorAlert, PlusUpsell, HlmBadgeImports, HlmButtonImports, HlmCardImports, HlmCheckboxImports, HlmSpinnerImports, HlmTextareaImports],
  providers: [provideIcons({ lucideArrowLeft, lucideBookOpenText, lucideCheck, lucideClapperboard, lucideClipboardPaste, lucideFileUp, lucidePlus, lucideRotateCcw })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .drop { border: 2px dashed var(--border); transition: border-color .15s, background-color .15s; }
    .drop.over, .drop:hover { border-color: var(--primary); background: color-mix(in oklch, var(--primary) 6%, transparent); }
    mark { background: color-mix(in oklch, var(--primary) 22%, transparent); color: inherit; border-radius: .25rem; padding: 0 2px; }
  `,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" routerLink="/practice" class="self-start">
        <ng-icon name="lucideArrowLeft" />
        Практика
      </a>
      <div>
        <h1 class="text-2xl font-semibold tracking-tight">Субтитры</h1>
        <p class="text-muted-foreground text-sm">Загрузите субтитры серии или фильма — покажем, сколько слов вы понимаете и какие выучить, чтобы понимать почти всё.</p>
        @if (plus.enabled() && quota(); as q) {
          <p class="text-muted-foreground mt-1 text-xs">
            Бесплатно в этом месяце: {{ q.used }} из {{ q.limit }} разборов. Тот же файл на другом уровне не считается.
            <a routerLink="/plus" class="text-primary hover:underline">Без ограничений — в Plus</a>
          </p>
        }
      </div>

      <!-- Уровень: по нему оцениваем, какие слова, скорее всего, уже знакомы -->
      <div class="flex flex-wrap items-center gap-1.5" role="group" aria-label="Ваш уровень">
        <span class="text-muted-foreground me-1 text-sm">Ваш уровень:</span>
        @for (l of levels; track l) {
          <button hlmBtn size="sm" type="button" [variant]="level() === l ? 'default' : 'outline'" [disabled]="busy()" (click)="setLevel(l)">{{ l }}</button>
        }
      </div>

      @if (upsell(); as u) {
        <app-plus-upsell [message]="u" title="Бесплатные разборы в этом месяце закончились" />
      } @else if (error(); as e) {
        <app-error-alert [message]="e" />
      }

      @if (result(); as r) {
        <!-- Итог -->
        <section hlmCard class="gap-4 px-5 py-5">
          <div class="flex flex-wrap items-center gap-2">
            <ng-icon name="lucideClapperboard" class="text-muted-foreground" />
            <span class="text-muted-foreground min-w-0 truncate text-sm">{{ fileName() || 'Вставленный текст' }}</span>
            <span hlmBadge variant="secondary">{{ r.level }}</span>
          </div>
          <div class="flex flex-wrap items-end gap-x-4 gap-y-1">
            <span class="text-5xl font-semibold tabular-nums">{{ r.knownPercent }}%</span>
            <span class="text-muted-foreground pb-1.5">слов вы, скорее всего, понимаете</span>
          </div>
          <div class="bg-muted relative h-3 overflow-hidden rounded-full" role="img" [attr.aria-label]="r.knownPercent + '%'">
            <div class="bg-primary h-full rounded-full transition-all" [style.width.%]="r.knownPercent"></div>
            <span class="bg-foreground/40 absolute inset-y-0 w-0.5" style="left: 90%" aria-hidden="true"></span>
            <span class="bg-foreground/40 absolute inset-y-0 w-0.5" style="left: 95%" aria-hidden="true"></span>
          </div>
          <ul class="flex flex-col gap-1 text-sm">
            @for (goal of goals(); track goal.percent) {
              <li class="flex items-center gap-2">
                @if (goal.needed === 0) {
                  <ng-icon name="lucideCheck" class="text-success" />
                  <span><b>{{ goal.percent }}%</b>&ngsp;<span>уже понимаете</span></span>
                } @else if (goal.needed > 0) {
                  <span class="bg-primary/15 text-primary rounded-full px-2 py-0.5 text-xs font-semibold tabular-nums">{{ goal.needed }}</span>
                  <span><span>{{ wordsLabel(goal.needed) }}</span>&ngsp;<span>выучить, чтобы понимать</span>&ngsp;<b>{{ goal.percent }}%</b></span>
                } @else {
                  <span class="text-muted-foreground"><b>{{ goal.percent }}%</b>&ngsp;<span>— в субтитрах много редких слов, выучите сначала первые из списка</span></span>
                }
              </li>
            }
          </ul>
          <dl class="grid grid-cols-2 gap-3 text-sm sm:grid-cols-4">
            <div><dt class="text-muted-foreground">Слов в репликах</dt><dd class="text-lg font-semibold tabular-nums">{{ r.total }}</dd></div>
            <div><dt class="text-muted-foreground">Разных слов</dt><dd class="text-lg font-semibold tabular-nums">{{ r.unique }}</dd></div>
            <div><dt class="text-muted-foreground">Из вашего словаря</dt><dd class="text-lg font-semibold tabular-nums">{{ r.mine }}</dd></div>
            <div><dt class="text-muted-foreground">Имена (не считаем)</dt><dd class="text-lg font-semibold tabular-nums">{{ r.names }}</dd></div>
          </dl>
          <p class="text-muted-foreground text-xs">Знакомыми считаем слова из вашего словаря и частые слова вашего уровня — это оценка, а не тест. Имена и междометия (uh, hmm) не учитываем.</p>
          <div class="flex flex-col gap-2 sm:flex-row">
            <button hlmBtn variant="outline" type="button" class="h-11" (click)="reading.set(!reading())">
              <ng-icon [name]="reading() ? 'lucideClapperboard' : 'lucideBookOpenText'" />
              {{ reading() ? 'К списку слов' : 'Читать субтитры' }}
            </button>
            <button hlmBtn variant="ghost" type="button" class="h-11" (click)="reset()">
              <ng-icon name="lucideRotateCcw" />
              Другие субтитры
            </button>
          </div>
        </section>

        @if (reading()) {
          <app-reader [body]="r.text" />
        } @else {
          <!-- Что выучить -->
          <section class="flex flex-col gap-3">
            <div class="flex flex-wrap items-center gap-2">
              <h2 class="me-auto text-lg font-semibold">Что выучить</h2>
              @if (toAdd().length > 0) {
                <button hlmBtn variant="ghost" size="sm" type="button" [disabled]="busy()" (click)="selectTop()">Выбрать первые {{ topCount() }}</button>
              }
              @if (selected().size > 0) {
                <button hlmBtn variant="ghost" size="sm" type="button" [disabled]="busy()" (click)="selected.set(empty())">Снять выбор</button>
              }
            </div>
            @if (r.toLearn.length === 0) {
              <p class="text-muted-foreground py-4 text-center">Незнакомых слов не нашлось — смотрите спокойно!</p>
            } @else {
              <p class="text-muted-foreground -mt-2 text-sm">Сначала — слова, которые встречаются чаще всего: каждое из них сразу прибавляет понимания.</p>
            }
            <ul class="flex flex-col gap-2">
              @for (w of shown(); track w.text) {
                <li hlmCard class="flex-row items-start gap-3 px-4 py-3" [class.opacity-70]="added().has(w.text)">
                  @if (added().has(w.text)) {
                    <span class="text-success mt-0.5 flex size-4 shrink-0 items-center justify-center" title="В словаре"><ng-icon name="lucideCheck" /></span>
                  } @else {
                    <hlm-checkbox class="mt-1" [checked]="selected().has(w.text)" [disabled]="busy()" (checkedChange)="toggle(w.text, $event)" [attr.aria-label]="'Выбрать: ' + w.text" />
                  }
                  <div class="flex min-w-0 flex-1 flex-col gap-1">
                    <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
                      <button type="button" class="text-lg font-semibold hover:underline" lang="en" [disabled]="added().has(w.text) || busy()" (click)="toggle(w.text, !selected().has(w.text))">{{ w.text }}</button>
                      <app-speak-button [text]="w.text" />
                      <span class="text-muted-foreground text-xs tabular-nums" title="Сколько раз встречается">×{{ w.count }}</span>
                      @if (w.level) {
                        <span hlmBadge variant="outline">{{ w.level }}</span>
                      }
                      @if (added().has(w.text)) {
                        <span class="text-success text-xs font-medium">В словаре</span>
                      }
                    </div>
                    @if (w.translations.length > 0) {
                      <p class="text-sm">{{ w.translations.join(', ') }}</p>
                    } @else {
                      <p class="text-muted-foreground text-sm">Перевод подберём при добавлении</p>
                    }
                    <p class="text-muted-foreground text-sm" lang="en">
                      @for (part of example(w); track $index) {
                        @if (part.hit) {<mark>{{ part.text }}</mark>} @else {<ng-container>{{ part.text }}</ng-container>}
                      }
                    </p>
                  </div>
                </li>
              }
            </ul>
            @if (shown().length < r.toLearn.length) {
              <button hlmBtn variant="outline" type="button" class="self-center" (click)="limit.set(limit() + PAGE)">Показать ещё</button>
            }
          </section>

          @if (r.myWords.length > 0) {
            <section class="flex flex-col gap-2">
              <h2 class="text-lg font-semibold">Ваши слова в этих субтитрах</h2>
              <p class="text-muted-foreground -mt-1 text-sm">Хороший повод повторить их перед просмотром.</p>
              <div class="flex flex-wrap gap-1.5">
                @for (w of r.myWords; track w.text) {
                  <span hlmBadge variant="secondary" lang="en">{{ w.text }} <span class="text-muted-foreground ms-1 tabular-nums">×{{ w.count }}</span></span>
                }
              </div>
            </section>
          }

          <!-- Кнопка добавления держится внизу экрана, пока есть выбранные слова -->
          @if (selected().size > 0) {
            <div class="bg-background/90 sticky bottom-0 z-10 -mx-4 border-t px-4 py-3 backdrop-blur sm:mx-0 sm:rounded-2xl sm:border">
              <button hlmBtn type="button" class="h-12 w-full" [disabled]="busy()" (click)="addSelected()">
                @if (busy()) {
                  <hlm-spinner class="size-4" aria-hidden="true" />
                  <span>Добавляем…</span>&ngsp;<span class="tabular-nums">{{ progress() }}</span>
                } @else {
                  <ng-icon name="lucidePlus" />
                  <span>В мои слова:</span>&ngsp;<span class="tabular-nums">{{ selected().size }}</span>
                }
              </button>
            </div>
          }
        }
      } @else {
        <!-- Загрузка файла -->
        <input #file type="file" accept=".srt,.vtt,.ass,.ssa,.sub,.txt,text/plain,text/vtt" class="hidden" (change)="pickFile(file)" />
        <button
          type="button"
          class="drop flex flex-col items-center gap-2 rounded-3xl px-6 py-10 text-center"
          [class.over]="dragOver()"
          [disabled]="busy()"
          (click)="file.click()"
          (dragover)="$event.preventDefault(); dragOver.set(true)"
          (dragleave)="dragOver.set(false)"
          (drop)="drop($event)"
        >
          @if (busy()) {
            <hlm-spinner aria-hidden="true" />
            <span class="font-semibold">Разбираем субтитры…</span>
          } @else {
            <span class="bg-primary/15 text-primary flex size-12 items-center justify-center rounded-2xl"><ng-icon name="lucideFileUp" class="text-2xl" /></span>
            <span class="font-semibold">Выберите файл субтитров</span>
            <span class="text-muted-foreground text-sm">или перетащите его сюда · .srt, .vtt, .ass на английском</span>
          }
        </button>

        @if (pasting()) {
          <textarea
            hlmTextarea
            rows="10"
            lang="en"
            class="text-base"
            aria-label="Субтитры или текст на английском"
            placeholder="Paste subtitles or any English text here…"
            [ngModel]="draft()"
            (ngModelChange)="draft.set($event)"
          ></textarea>
          <button hlmBtn type="button" class="h-12 w-full sm:w-auto sm:self-start" [disabled]="busy() || !canAnalyzeDraft()" (click)="analyzeDraft()">Разобрать</button>
        } @else {
          <button hlmBtn variant="ghost" size="sm" type="button" class="self-start" (click)="pasting.set(true)">
            <ng-icon name="lucideClipboardPaste" />
            Вставить текст вместо файла
          </button>
        }

        <div class="text-muted-foreground flex flex-col gap-1 text-sm">
          <p><b class="text-foreground">Где взять субтитры?</b> На сайтах с субтитрами (например, OpenSubtitles или Subscene) — найдите серию и скачайте английские. Часто они лежат и рядом с самим видео.</p>
          <p>Файл не сохраняется: мы только считаем слова.</p>
        </div>
      }
    </div>
  `,
})
export class Subtitles {
  private readonly api = inject(Api);
  protected readonly plus = inject(PlusStatus);

  protected readonly levels = CEFR_LEVELS;
  protected readonly PAGE = PAGE;
  protected readonly level = signal<CefrLevel>('B1');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Бесплатный лимит закончился — приглашение в Plus вместо ошибки. */
  protected readonly upsell = signal<string | null>(null);
  /** Сколько бесплатных разборов использовано; null — Plus (без ограничений) или ещё не загружено. */
  protected readonly quota = signal<QuotaDto | null>(null);
  protected readonly dragOver = signal(false);
  protected readonly pasting = signal(false);
  protected readonly draft = signal('');
  protected readonly fileName = signal<string | null>(null);
  protected readonly result = signal<SubtitleAnalysisDto | null>(null);
  protected readonly reading = signal(false);
  protected readonly limit = signal(PAGE);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  protected readonly added = signal<ReadonlySet<string>>(new Set());
  protected readonly progress = signal('');
  /** Последний разобранный текст — чтобы пересчитать при смене уровня, не загружая файл заново. */
  private source = '';
  /** Уровень сменили вручную — уровень из программы его не перезапишет. */
  private levelChosen = false;

  protected readonly canAnalyzeDraft = computed(() => /[A-Za-z]{2,}/.test(this.draft()));
  protected readonly shown = computed(() => this.result()?.toLearn.slice(0, this.limit()) ?? []);
  protected readonly toAdd = computed(() => (this.result()?.toLearn ?? []).filter((w) => !this.added().has(w.text)));
  protected readonly goals = computed(() => {
    const r = this.result();
    return r ? [{ percent: 90, needed: Number(r.neededFor90) }, { percent: 95, needed: Number(r.neededFor95) }] : [];
  });
  /** «Выбрать первые N»: столько, сколько нужно до 90% (если набирается), но не больше 20 за раз. */
  protected readonly topCount = computed(() => {
    const r = this.result();
    const need = r ? Number(r.neededFor90) : 0;
    return Math.min(this.toAdd().length, need > 0 ? Math.min(need, 20) : 20);
  });

  constructor() {
    void this.loadQuota();
    // Уровень по умолчанию — из программы (тест уровня); не прошёл тест — B1.
    void this.api
      .invoke(getLearningPlan)
      .then((plan) => {
        const vocabulary = plan.levels.find((l) => l.skill === 'Vocabulary')?.level ?? plan.overall;
        if (vocabulary && !this.levelChosen) this.level.set(vocabulary as CefrLevel);
      })
      .catch(() => undefined);
  }

  protected wordsLabel(n: number): string {
    return plural(n);
  }

  protected empty(): ReadonlySet<string> {
    return new Set();
  }

  protected example(w: SubtitleWordDto) {
    return exampleParts(w.example, w.forms);
  }

  protected setLevel(level: CefrLevel): void {
    this.levelChosen = true;
    if (level === this.level()) return;
    this.level.set(level);
    if (this.source) void this.analyze(this.source);
  }

  protected async pickFile(input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    input.value = '';
    if (file) await this.readFile(file);
  }

  protected async drop(event: DragEvent): Promise<void> {
    event.preventDefault();
    this.dragOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) await this.readFile(file);
  }

  protected analyzeDraft(): void {
    this.fileName.set(null);
    void this.analyze(this.draft());
  }

  protected reset(): void {
    this.result.set(null);
    this.source = '';
    this.fileName.set(null);
    this.error.set(null);
    this.upsell.set(null);
    this.reading.set(false);
  }

  protected toggle(text: string, on: boolean): void {
    this.selected.update((set) => {
      const next = new Set(set);
      if (on) next.add(text);
      else next.delete(text);
      return next;
    });
  }

  protected selectTop(): void {
    this.selected.set(new Set(this.toAdd().slice(0, this.topCount()).map((w) => w.text)));
  }

  protected async addSelected(): Promise<void> {
    const r = this.result();
    if (!r || this.busy()) return;
    const words = r.toLearn.filter((w) => this.selected().has(w.text)).map((w) => ({ text: w.text, example: w.example }));
    this.busy.set(true);
    let addedCount = 0;
    try {
      for (let i = 0; i < words.length; i += ADD_CHUNK) {
        this.progress.set(`${i}/${words.length}`);
        const chunk = words.slice(i, i + ADD_CHUNK);
        const res = await this.api.invoke(addSubtitleWords, { body: { words: chunk } });
        addedCount += res.added.length;
        // Перевод, найденный при добавлении, сразу показываем в списке.
        const found = new Map(res.added.map((a) => [a.text, a.translations]));
        this.result.update((cur) =>
          cur ? { ...cur, toLearn: cur.toLearn.map((w) => (found.get(w.text)?.length && w.translations.length === 0 ? { ...w, translations: found.get(w.text)! } : w)) } : cur,
        );
        // И добавленные, и «уже были в словаре» — больше не предлагаем.
        this.added.update((set) => new Set([...set, ...chunk.map((w) => w.text)]));
        this.selected.update((set) => new Set([...set].filter((t) => !chunk.some((w) => w.text === t))));
      }
      toast.success(`В словарь добавлено: ${addedCount}`, { description: 'Новые слова появятся в занятиях.' });
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось добавить слова. Попробуйте ещё раз.'));
    } finally {
      this.busy.set(false);
      this.progress.set('');
    }
  }

  private async readFile(file: File): Promise<void> {
    if (file.size > MAX_FILE_BYTES) {
      this.error.set('Файл больше 1 МБ — это не похоже на субтитры. Нужен .srt, .vtt или .ass.');
      return;
    }
    this.fileName.set(file.name);
    await this.analyze(await file.text());
  }

  private async analyze(text: string): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.upsell.set(null);
    try {
      const result = await this.api.invoke(analyzeSubtitles, { body: { text, level: this.level() } });
      void this.loadQuota();
      this.source = text;
      this.result.set(result);
      this.limit.set(PAGE);
      this.selected.set(new Set());
      this.reading.set(false);
    } catch (e) {
      if (isPlusRequired(e)) this.upsell.set(problemMessage(e));
      else this.error.set(problemMessage(e, 'Не удалось разобрать субтитры. Попробуйте ещё раз.'));
    } finally {
      this.busy.set(false);
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const limits = await this.api.invoke(getPlusLimits);
      this.quota.set(limits.plus ? null : limits.subtitles);
    } catch {
      // не получилось — просто не покажем счётчик
    }
  }
}
