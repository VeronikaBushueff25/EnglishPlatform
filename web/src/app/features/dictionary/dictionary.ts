import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck, lucideFileUp, lucideListChecks, lucidePlus, lucideWandSparkles } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmBadgeImports } from '@spartan-ng/helm/badge';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { addMyWord, bulkUpdateMyWords, listCategories, listLexemes, listMyWords, loadTopicWords, setMyWordsStage } from '../../core/api/functions';
import { LexemeSummaryDto } from '../../core/api/models/lexeme-summary-dto';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { Pager } from '../../shared/pager';
import { SpeakButton } from '../../shared/pronunciation';
import { WordLookup, looksEnglish } from '../../shared/word-lookup';
import { STAGES, stageOf } from '../../shared/word-progress';
import { listMyWordProgress } from '../../core/api/fn/my-words/list-my-word-progress';
import { BulkBar, BulkChange, STAGE_OPTIONS } from './bulk-bar';
import { ExportWords } from './export-words';
import { EMPTY_FILTER, LexemeFilterValue, LexemeFilters, filterQuery } from './lexeme-filters';
import { TopicChoice, TopicPicker } from './topic-picker';
import { LEXEME_TYPE_LABELS, formatTranscription, fromBase, plural } from './vocabulary-labels';

const PAGE_SIZE = 20;
/** Если по теме в базе меньше стольких слов, при выборе сразу подгружаем ещё из словаря. */
const TOPIC_AUTOLOAD_BELOW = 8;

interface ActiveTopic extends TopicChoice {
  total: number;
  hasMore: boolean;
  /** Последняя подгрузка ничего не добавила. */
  nothingNew: boolean;
}

type Tab = 'mine' | 'base';

/** Словарь: свои слова и общая база с поиском и фильтрами. Вкладка хранится в адресе (?tab=base). */
@Component({
  selector: 'app-dictionary',
  imports: [
    WordLookup,
    NgTemplateOutlet,
    RouterLink,
    NgIcon,
    ErrorAlert,
    LexemeFilters,
    Pager,
    SpeakButton,
    HlmBadgeImports,
    HlmButtonImports,
    HlmCardImports,
    HlmSpinnerImports,
    BulkBar,
    ExportWords,
    TopicPicker,
  ],
  providers: [provideIcons({ lucideCheck, lucideFileUp, lucideListChecks, lucidePlus, lucideWandSparkles })],
  templateUrl: './dictionary.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dictionary {
  private readonly api = inject(Api);
  private readonly router = inject(Router);

  /** Параметр адреса ?tab=… */
  readonly tabParam = input<string | undefined>(undefined, { alias: 'tab' });
  protected readonly tab = computed<Tab>(() => (this.tabParam() === 'base' ? 'base' : 'mine'));

  protected readonly typeLabels = LEXEME_TYPE_LABELS;
  protected readonly transcription = formatTranscription;

  protected readonly filter = signal<LexemeFilterValue>(EMPTY_FILTER);
  /** При смене вкладки или фильтра возвращаемся на первую страницу. */
  protected readonly page = linkedSignal({ source: () => [this.tab(), this.filter()], computation: () => 1 });

  protected readonly categories = resource({ loader: () => this.api.invoke(listCategories) });

  private readonly query = computed(() => ({ ...filterQuery(this.filter()), page: this.page(), pageSize: PAGE_SIZE }));

  protected readonly myWords = resource({
    params: () => (this.tab() === 'mine' ? this.query() : undefined),
    loader: ({ params }) => this.api.invoke(listMyWords, params),
  });

  /** Этап каждого слова (новое, учу, узнаю, использую) — одним запросом на весь словарь. */
  private readonly progress = resource({
    params: () => (this.tab() === 'mine' ? {} : undefined),
    loader: () => this.api.invoke(listMyWordProgress),
  });
  protected readonly stages = STAGES;
  protected readonly stageById = computed(() => new Map((this.progress.value() ?? []).map((p) => [p.userWordId, stageOf(p)])));

  protected readonly lexemes = resource({
    params: () => (this.tab() === 'base' ? { ...this.query(), sort: this.filter().sort } : undefined),
    loader: ({ params }) => this.api.invoke(listLexemes, params),
  });

  /** Состояние списка активной вкладки. */
  private readonly currentPage = computed(() => (this.tab() === 'mine' ? this.myWords.value() : this.lexemes.value()));
  protected readonly loaded = computed(() => this.currentPage() !== undefined);
  protected readonly loading = computed(() => (this.tab() === 'mine' ? this.myWords.isLoading() : this.lexemes.isLoading()));
  protected readonly totalCount = computed(() => Number(this.currentPage()?.totalCount ?? 0));
  protected readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZE)));
  protected readonly loadError = computed(() => {
    const error = this.tab() === 'mine' ? this.myWords.error() : this.lexemes.error();
    return error ? problemMessage(error, 'Не удалось загрузить слова.') : null;
  });
  /** В общей базе ничего — английское слово ищем во внешнем словаре (только поиск, без других фильтров). */
  protected readonly dictionaryQuery = computed(() => {
    const f = this.filter();
    const q = f.search.trim();
    return !f.type && !f.level && !f.categoryId && looksEnglish(q) && q.length >= 2 ? q : null;
  });
  /**
   * Английское слово ищем и во внешнем словаре, даже если в базе нашлось похожее: по «run» база может вернуть
   * только «running» и «overrun». Сервер ставит точное совпадение первым — если оно есть, карточка не нужна.
   * Ждём, пока список загрузится, чтобы не дёргать словарь на промежуточных запросах.
   */
  protected readonly dictionaryCard = computed(() => {
    const query = this.dictionaryQuery();
    if (!query || this.page() !== 1 || this.lexemes.isLoading() || !this.lexemes.hasValue()) return null;
    const first = this.lexemes.value().items[0];
    return first && first.text.trim().toLowerCase() === query.toLowerCase() ? null : query;
  });
  protected readonly filtered = computed(() => {
    const f = this.filter();
    return !!(f.search || f.type || f.level || f.categoryId);
  });

  /** Тема общей базы: выбранная в поле «Тема», с числом слов и признаком «можно подгрузить ещё». */
  protected readonly topic = signal<ActiveTopic | null>(null);
  protected readonly topicLoading = signal(false);
  /** Тема показывается, пока фильтр по её категории не сбросили (или пока первая подгрузка ещё идёт). */
  protected readonly activeTopic = computed(() => {
    const t = this.topic();
    return t && (t.categoryId ? t.categoryId === this.filter().categoryId : this.topicLoading()) ? t : null;
  });

  protected async pickTopic(choice: TopicChoice): Promise<void> {
    this.topic.set({ ...choice, total: choice.count, hasMore: choice.canLoad, nothingNew: false });
    this.filter.update((f) => ({ ...f, categoryId: choice.categoryId ?? '' }));
    // Слов по теме мало — сразу подгружаем из словаря; иначе показываем, что есть, и даём подгрузить ещё.
    if (choice.canLoad && choice.count < TOPIC_AUTOLOAD_BELOW) {
      await this.loadTopic();
    }
  }

  protected clearTopic(): void {
    this.topic.set(null);
    this.filter.update((f) => ({ ...f, categoryId: '' }));
  }

  protected async loadTopic(): Promise<void> {
    const t = this.topic();
    if (!t || this.topicLoading()) return;
    this.topicLoading.set(true);
    try {
      const result = await this.api.invoke(loadTopicWords, { body: { slug: t.slug || null, query: t.slug ? null : t.query, type: this.filter().type || null } });
      const added = Number(result.added);
      this.topic.set({
        slug: result.slug,
        query: null,
        name: result.name,
        categoryId: result.categoryId,
        count: Number(result.total),
        total: Number(result.total),
        canLoad: true,
        hasMore: result.hasMore,
        nothingNew: added === 0 && !result.hasMore && !result.dictionaryUnavailable,
      });
      if (result.dictionaryUnavailable) {
        toast.error('Словарь сейчас не отвечает — попробуйте подгрузить слова чуть позже.');
      } else if (added > 0) {
        toast.success(`Тема «${result.name}»: новых слов +${added}`);
      }
      if (result.categoryId && result.categoryId !== this.filter().categoryId) {
        this.filter.update((f) => ({ ...f, categoryId: result.categoryId! }));
      } else {
        this.lexemes.reload();
      }
      if (added > 0) this.categories.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось подгрузить слова по теме.'));
      if (!t.categoryId) this.topic.set(null);
    } finally {
      this.topicLoading.set(false);
    }
  }

  /** id слов общей базы, которые сейчас добавляются. */
  protected readonly adding = signal<ReadonlySet<string>>(new Set());

  /** Режим выбора слов для массового действия (только «Мои слова»). */
  protected readonly selecting = signal(false);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  protected readonly applying = signal(false);

  protected toggleSelecting(): void {
    this.selecting.update((v) => !v);
    this.selected.set(new Set());
  }

  protected toggle(id: string): void {
    this.selected.update((set) => {
      const next = new Set(set);
      if (!next.delete(id)) {
        next.add(id);
      }
      return next;
    });
  }

  protected selectPage(): void {
    const items = this.myWords.value()?.items ?? [];
    this.selected.update((set) => new Set([...set, ...items.map((w) => w.id)]));
  }

  /** Уровень и/или этап для выбранных слов. Этап меняет расписание повторений: слово окажется на выбранном шаге пути. */
  protected async applyBulk(change: BulkChange): Promise<void> {
    if (!change.level && !change.stage) {
      return;
    }
    const ids = [...this.selected()];
    this.applying.set(true);
    try {
      if (change.level) {
        const result = await this.api.invoke(bulkUpdateMyWords, { body: { ids, level: change.level } });
        toast.success(`Уровень ${change.level}: ${result.updated} ${plural(Number(result.updated))}`);
      }
      if (change.stage) {
        const result = await this.api.invoke(setMyWordsStage, { body: { ids, stage: change.stage } });
        const label = STAGE_OPTIONS.find((s) => s.value === change.stage)!.label;
        toast.success(`Этап «${label}»: ${result.updated} ${plural(Number(result.updated))}`);
        this.progress.reload();
      }
      this.selecting.set(false);
      this.selected.set(new Set());
      this.myWords.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось применить изменения.'));
    } finally {
      this.applying.set(false);
    }
  }

  protected selectTab(tab: Tab): void {
    this.selecting.set(false);
    this.selected.set(new Set());
    void this.router.navigate([], { queryParams: { tab: tab === 'base' ? 'base' : null }, replaceUrl: true });
  }

  protected async add(lexeme: LexemeSummaryDto): Promise<void> {
    this.adding.update((s) => new Set(s).add(lexeme.id));
    try {
      const word = await this.api.invoke(addMyWord, { body: fromBase(lexeme.id) });
      this.lexemes.update((page) =>
        page ? { ...page, items: page.items.map((l) => (l.id === lexeme.id ? { ...l, myWordId: word.id } : l)) } : page,
      );
      toast.success(`«${lexeme.text}» в вашем словаре`);
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось добавить слово.'));
    } finally {
      this.adding.update((s) => {
        const next = new Set(s);
        next.delete(lexeme.id);
        return next;
      });
    }
  }
}
