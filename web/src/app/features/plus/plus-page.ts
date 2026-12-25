import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, resource, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideBookOpenText, lucideCheck, lucideClapperboard, lucideCopy, lucideGift, lucidePawPrint, lucideTextSelect } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { Api } from '../../core/api/api';
import { getPlusLimits } from '../../core/api/fn/plus/get-plus-limits';
import { getPlusOffer } from '../../core/api/fn/plus/get-plus-offer';
import { redeemPlusPromo } from '../../core/api/fn/plus/redeem-plus-promo';
import { AuthService } from '../../core/auth/auth.service';
import { problemMessage } from '../../core/http/problem';
import { PlusStatus } from '../../shared/plus-status';
import { PetStore, stageOf } from '../pet/pet-store';
import { PetView } from '../pet/pet-view';
import { toSpecies } from '../pet/pet-art';

/** Окрас Plus для витрины — того же зверька, что у пользователя. */
const SHOWCASE: Record<string, string> = { cat: 'galaxy', corgi: 'merle', hamster: 'panda' };

/**
 * Owlish Plus (/plus): что входит, сколько стоит и как получить. Оплаты в приложении пока нет — человек платит
 * по ссылке, указывает почту аккаунта, а Plus включают в админке. Есть и промокоды.
 */
@Component({
  selector: 'app-plus-page',
  imports: [DatePipe, FormsModule, RouterLink, NgIcon, PetView, HlmButtonImports, HlmCardImports, HlmInputImports],
  providers: [provideIcons({ lucideBookOpenText, lucideCheck, lucideClapperboard, lucideCopy, lucideGift, lucidePawPrint, lucideTextSelect })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mx-auto flex max-w-2xl flex-col gap-5">
      <section class="flex flex-col items-center gap-3 text-center sm:flex-row sm:text-start">
        <app-pet-view class="w-36 shrink-0" [species]="species()" [palette]="showcasePalette()" mood="happy" [stage]="stage()" accessory="gradcap" label="Питомец в шапочке выпускника" />
        <div>
          <h1 class="text-2xl font-semibold tracking-tight">Owlish Plus</h1>
          <p class="text-muted-foreground mt-2">
            Учиться в Owlish можно бесплатно и без ограничений: словарь, занятия, повторения, грамматика, тексты и игры.
            Plus нужен тем, кто учит язык по сериалам и своим текстам. И это способ помочь Owlish развиваться.
          </p>
        </div>
      </section>

      @if (plus.active()) {
        <section class="rounded-3xl border border-violet-300 bg-violet-50 p-4 dark:border-violet-400/40 dark:bg-violet-400/10">
          <p class="flex items-center gap-2 font-medium"><ng-icon name="lucideCheck" class="text-violet-600 dark:text-violet-300" /> Plus действует до {{ plus.until() | date: 'dd.MM.yyyy' }}</p>
          <p class="text-muted-foreground mt-1 text-sm">Спасибо, что поддерживаете Owlish! Продлить можно в любой момент — дни добавятся к концу подписки.</p>
        </section>
      }

      <section hlmCard class="gap-4 py-5">
        <div class="px-5"><h2 class="font-semibold">Что входит в Plus</h2></div>
        <ul class="flex flex-col gap-4 px-5">
          <li class="flex gap-3">
            <span class="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-rose-100 text-rose-700 dark:bg-rose-400/15 dark:text-rose-200"><ng-icon name="lucideClapperboard" /></span>
            <div>
              <p class="font-medium">Субтитры без ограничений</p>
              <p class="text-muted-foreground text-sm">Загрузили серию — видите, какую долю слов понимаете и какие слова выучить, чтобы понимать почти всё. Бесплатно — {{ offer()?.subtitlesPerMonth ?? 2 }} разбора в месяц.</p>
              @if (limits(); as l) {
                @if (!l.plus) {
                  <p class="text-muted-foreground mt-1 text-xs">В этом месяце: {{ l.subtitles.used }} из {{ l.subtitles.limit }}</p>
                }
              }
            </div>
          </li>
          <li class="flex gap-3">
            <span class="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-sky-100 text-sky-700 dark:bg-sky-400/15 dark:text-sky-200"><ng-icon name="lucideBookOpenText" /></span>
            <div>
              <p class="font-medium">Мои тексты без ограничений</p>
              <p class="text-muted-foreground text-sm">Статьи, книги, тексты песен сохраняются в вашей библиотеке: видны с любого устройства, сами получают уровень, отмечаются прочитанными. Бесплатно — {{ offer()?.textsPerMonth ?? 3 }} текста в месяц.</p>
              @if (limits(); as l) {
                @if (!l.plus) {
                  <p class="text-muted-foreground mt-1 text-xs">В этом месяце: {{ l.texts.used }} из {{ l.texts.limit }}</p>
                }
              }
            </div>
          </li>
          <li class="flex gap-3">
            <span class="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-amber-100 text-amber-800 dark:bg-amber-400/15 dark:text-amber-200"><ng-icon name="lucideTextSelect" /></span>
            <div>
              <p class="font-medium">Фразы и предложения при чтении</p>
              <p class="text-muted-foreground text-sm">Выделяйте не одно слово, а сколько нужно: фразу, предложение, абзац. Owlish покажет перевод каждого слова, озвучит отрывок медленно и сохранит его в словарь.</p>
            </div>
          </li>
          <li class="flex gap-3">
            <span class="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-violet-100 text-violet-700 dark:bg-violet-400/15 dark:text-violet-200"><ng-icon name="lucidePawPrint" /></span>
            <div>
              <p class="font-medium">Питомец Plus</p>
              <p class="text-muted-foreground text-sm">Космический котик, корги «голубой мерль» и хомяк-панда, заколка-звёздочка и шапочка выпускника.</p>
            </div>
          </li>
        </ul>
      </section>

      @if (offer(); as o) {
        <section hlmCard class="gap-3 py-5">
          <div class="px-5">
            <h2 class="font-semibold">Как получить Plus</h2>
            @if (o.priceMonth || o.priceYear) {
              <p class="mt-2 flex flex-wrap items-baseline gap-x-4 gap-y-1">
                @if (o.priceMonth) {
                  <span><span class="text-2xl font-semibold tabular-nums">{{ o.priceMonth }} ₽</span>&ngsp;<span class="text-muted-foreground text-sm">в месяц</span></span>
                }
                @if (o.priceYear) {
                  <span><span class="text-2xl font-semibold tabular-nums">{{ o.priceYear }} ₽</span>&ngsp;<span class="text-muted-foreground text-sm">в год</span></span>
                }
              </p>
            }
          </div>
          @if (o.payUrl) {
            <ol class="text-muted-foreground flex list-decimal flex-col gap-1.5 px-5 ps-10 text-sm">
              <li>Оплатите по кнопке ниже — картой или через СБП.</li>
              <li>
                В комментарии к оплате укажите почту, с которой входите в Owlish.
                @if (auth.user(); as u) {
                  <button type="button" class="text-foreground hover:text-primary inline-flex items-center gap-1 font-medium" title="Скопировать" (click)="copyEmail(u.email)">
                    {{ u.email }} <ng-icon name="lucideCopy" class="size-3.5" />
                  </button>
                }
              </li>
              <li>Plus включится в течение дня — увидите его здесь и в профиле.</li>
            </ol>
            <div class="flex flex-wrap items-center gap-3 px-5">
              <a hlmBtn [href]="o.payUrl" target="_blank" rel="noopener" class="h-11">Оплатить Plus</a>
              @if (o.contact) {
                <p class="text-muted-foreground text-sm">Вопросы и «оплатил(а), а Plus нет»: {{ o.contact }}</p>
              }
            </div>
          } @else {
            <p class="text-muted-foreground px-5 text-sm">Оплата скоро появится. Пока Plus можно получить по промокоду.</p>
          }
        </section>
      }

      @if (auth.isAuthenticated()) {
        <section class="rounded-3xl border p-4">
          <h2 class="flex items-center gap-2 font-medium"><ng-icon name="lucideGift" /> Есть промокод?</h2>
          <form class="mt-3 flex flex-wrap gap-2" (submit)="$event.preventDefault(); redeem()">
            <input hlmInput class="min-w-0 flex-1 not-placeholder-shown:uppercase" name="code" autocomplete="off" aria-label="Промокод" placeholder="Например, OWLWINTER"
                   [ngModel]="code()" (ngModelChange)="code.set($event)" />
            <button hlmBtn type="submit" [disabled]="busy() || code().trim().length < 4">Применить</button>
          </form>
        </section>
      } @else {
        <p class="text-muted-foreground text-center text-sm">
          <a routerLink="/register" class="text-primary hover:underline">Зарегистрируйтесь</a> или <a routerLink="/login" class="text-primary hover:underline">войдите</a>, чтобы оформить Plus.
        </p>
      }

      <section class="text-muted-foreground rounded-3xl border border-dashed p-4 text-sm">
        <p class="text-foreground font-medium">Что остаётся бесплатным</p>
        <p class="mt-1">
          Всё, чем вы пользуетесь сейчас: словарь и свои слова, занятия и повторения, тест уровня и программа, грамматика, библиотека текстов, «Свой текст»,
          игры, статистика, друзья и питомец. Plus ничего из этого не забирает и не ускоряет учёбу за деньги.
        </p>
      </section>
    </div>
  `,
})
export class PlusPage {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  protected readonly plus = inject(PlusStatus);
  private readonly petStore = inject(PetStore);

  protected readonly code = signal('');
  protected readonly busy = signal(false);

  private readonly offerResource = resource({ loader: () => this.api.invoke(getPlusOffer) });
  protected readonly offer = computed(() => (this.offerResource.hasValue() ? this.offerResource.value() : null));
  private readonly limitsResource = resource({
    params: () => (this.auth.isAuthenticated() ? { until: this.plus.until() } : undefined),
    loader: () => this.api.invoke(getPlusLimits),
  });
  protected readonly limits = computed(() => (this.limitsResource.hasValue() ? this.limitsResource.value() : null));

  protected readonly species = computed(() => toSpecies(this.petStore.pet()?.species ?? 'cat'));
  protected readonly showcasePalette = computed(() => SHOWCASE[this.species()]);
  protected readonly stage = computed(() => (this.petStore.pet() ? stageOf(this.petStore.pet()!) : 'teen'));

  constructor() {
    if (this.auth.isAuthenticated()) {
      void this.petStore.load();
      void this.plus.refresh();
    }
  }

  protected async redeem(): Promise<void> {
    this.busy.set(true);
    try {
      const result = await this.api.invoke(redeemPlusPromo, { body: { code: this.code().trim() } });
      this.code.set('');
      await this.plus.refresh();
      await this.petStore.load(true);
      toast.success(`Plus на ${result.days} дн. включён!`, { description: 'Субтитры, свои тексты и питомец Plus уже ваши.' });
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось применить промокод.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async copyEmail(email: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(email);
      toast.success('Почта скопирована');
    } catch {
      // нет доступа к буферу — почта и так на экране
    }
  }
}
