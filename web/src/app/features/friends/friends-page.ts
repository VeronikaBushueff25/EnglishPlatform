import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, resource, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideBell, lucideCheck, lucideCopy, lucideSearch, lucideShare2, lucideX } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { HlmTextareaImports } from '@spartan-ng/helm/textarea';
import { Api } from '../../core/api/api';
import {
  acceptFriendRequest,
  deleteFriendRequest,
  getFriendsFeed,
  getMySocialProfile,
  listBlockedUsers,
  listFriendRequests,
  listFriends,
  listNotifications,
  markNotificationsRead,
  nudgeFriend,
  reactToFeedItem,
  removeFeedReaction,
  saveMySocialProfile,
  searchPeople,
  sendFriendRequest,
  treatFriendPet,
  unblockUser,
  waveToFriend,
} from '../../core/api/functions';
import { FeedItemDto } from '../../core/api/models/feed-item-dto';
import { FriendDto } from '../../core/api/models/friend-dto';
import { PublicProfileDto } from '../../core/api/models/public-profile-dto';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { SocialBadge } from '../../shared/social-badge';
import { toSpecies } from '../pet/pet-art';
import { PetStore, baseMood, stageOf } from '../pet/pet-store';
import { PetView } from '../pet/pet-view';
import * as icons from './friends-labels';
import { FALLBACK_STYLE, FEED_STYLE, NOTIFICATION_STYLE, REACTIONS, ago, feedText, friendMood, friendStage, inviteUrl, notificationText } from './friends-labels';
import { FriendsYard, YardPet } from './friends-yard';

type Tab = 'friends' | 'feed' | 'alerts' | 'find' | 'profile';

const TABS: { key: Tab; label: string }[] = [
  { key: 'friends', label: 'Друзья' },
  { key: 'feed', label: 'Лента' },
  { key: 'alerts', label: 'Уведомления' },
  { key: 'find', label: 'Найти и позвать' },
  { key: 'profile', label: 'Мой профиль' },
];

/** Друзья (/friends): двор с питомцами, список с делами для друга, лента, уведомления, поиск, приглашение, профиль. */
@Component({
  selector: 'app-friends-page',
  imports: [NgTemplateOutlet, FormsModule, RouterLink, NgIcon, ErrorAlert, PetView, FriendsYard, HlmButtonImports, HlmCardImports, HlmInputImports, HlmSpinnerImports, HlmTextareaImports],
  providers: [
    provideIcons({
      lucideBell, lucideCheck, lucideCopy, lucideSearch, lucideShare2, lucideX,
      lucideBellRing: icons.lucideBellRing, lucideBird: icons.lucideBird, lucideBookOpen: icons.lucideBookOpen, lucideCookie: icons.lucideCookie,
      lucideFlame: icons.lucideFlame, lucideGraduationCap: icons.lucideGraduationCap, lucideHand: icons.lucideHand, lucideHandshake: icons.lucideHandshake,
      lucideHeart: icons.lucideHeart, lucideMedal: icons.lucideMedal, lucideMoon: icons.lucideMoon, lucidePartyPopper: icons.lucidePartyPopper,
      lucidePawPrint: icons.lucidePawPrint, lucideSparkles: icons.lucideSparkles, lucideStar: icons.lucideStar, lucideThumbsUp: icons.lucideThumbsUp,
      lucideUserCheck: icons.lucideUserCheck, lucideUserPlus: icons.lucideUserPlus,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <div>
        <h1 class="text-2xl font-semibold tracking-tight">Друзья</h1>
        <p class="text-muted-foreground text-sm">Учиться вместе веселее: машите друг другу, угощайте питомцев и напоминайте о занятиях.</p>
      </div>

      @if (profile.error()) {
        <app-error-alert message="Не удалось загрузить профиль." />
      } @else if (!profile.hasValue()) {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      } @else if (!profile.value().nickname) {
        <section hlmCard class="gap-3 py-5">
          <div class="px-5">
            <h2 class="text-lg font-semibold">Придумайте ник</h2>
            <p class="text-muted-foreground text-sm">По нику вас найдут друзья — почту никто не увидит. Латинские буквы, цифры, точка и «_».</p>
          </div>
          <ng-container *ngTemplateOutlet="profileForm" />
        </section>
      } @else {
        <div class="-mx-4 flex gap-1 overflow-x-auto px-4 pb-1" role="tablist">
          @for (t of tabs; track t.key) {
            <button type="button" role="tab" class="relative shrink-0 rounded-full border px-3 py-1.5 text-sm transition-colors"
                    [attr.aria-selected]="tab() === t.key"
                    [class]="tab() === t.key ? 'bg-primary text-primary-foreground border-primary' : 'hover:border-primary/50'"
                    (click)="go(t.key)">
              {{ t.label }}
              @if (t.key === 'alerts' && badge.count() > 0) {
                <span class="bg-rose-200 text-rose-900 dark:bg-rose-400/35 dark:text-rose-50 ms-1 inline-block min-w-5 rounded-full px-1.5 text-center text-[11px] leading-5 font-semibold tabular-nums">{{ badge.count() }}</span>
              }
            </button>
          }
        </div>

        @switch (tab()) {
          @case ('friends') {
            @if (requests.hasValue() && requests.value().incoming.length > 0) {
              <button type="button" class="bg-primary/10 border-primary/30 flex items-center gap-2 rounded-2xl border p-3 text-start text-sm" (click)="go('alerts')">
                <ng-icon name="lucideUserPlus" class="text-primary" />
                Вас зовут в друзья: {{ requests.value().incoming.length }}. Посмотреть заявки
              </button>
            }
            @if (friends.error()) {
              <app-error-alert message="Не удалось загрузить друзей." />
            } @else if (friends.hasValue()) {
              @if (yard().length > 0) {
                <app-friends-yard [pets]="yard()" />
              }
              @if (friends.value().length === 0) {
                <section hlmCard class="items-center gap-3 px-5 py-8 text-center">
                  <span class="flex size-14 items-center justify-center rounded-full bg-amber-100 text-amber-700 dark:bg-amber-400/15 dark:text-amber-300" aria-hidden="true">
                    <ng-icon name="lucidePawPrint" size="28" />
                  </span>
                  <p class="font-medium">Пока здесь только ваш питомец</p>
                  <p class="text-muted-foreground max-w-md text-sm">Позовите друга по ссылке — когда он придёт, у обоих питомцев появится медальон дружбы.</p>
                  <button hlmBtn type="button" class="h-11" (click)="go('find')"><ng-icon name="lucideUserPlus" /> Позвать друга</button>
                </section>
              } @else {
                <ul class="flex flex-col gap-2">
                  @for (f of friends.value(); track f.userId) {
                    <li hlmCard class="gap-3 px-4 py-3">
                      <div class="flex items-center gap-3">
                        <a [routerLink]="['/friends', f.userId]" class="size-14 shrink-0" [attr.aria-label]="'В гости к ' + f.nickname">
                          @if (f.pet; as pet) {
                            <app-pet-view plain [interactive]="false" [species]="species(pet.species)" [palette]="pet.palette" [accessory]="pet.accessory"
                                          [stage]="stage(pet)" [mood]="mood(f)" class="block size-14" />
                          } @else {
                            <span class="bg-muted text-muted-foreground flex size-14 items-center justify-center rounded-full"><ng-icon name="lucideEgg" size="24" /></span>
                          }
                        </a>
                        <div class="min-w-0 flex-1">
                          <a [routerLink]="['/friends', f.userId]" class="block truncate font-medium hover:underline">{{ f.nickname }}</a>
                          <p class="text-muted-foreground text-xs">
                            @if (f.studiedToday) {
                              <span class="text-emerald-600 dark:text-emerald-400">✓ сегодня занимался</span>
                            } @else {
                              сегодня ещё не занимался
                            }
                            @if (num(f.streak) > 0) {
                              · <ng-icon name="lucideFlame" size="12" class="text-orange-500" /> {{ f.streak }}
                            }
                            @if (f.pet; as pet) {
                              · {{ pet.name }}, ур. {{ pet.level }}
                            }
                          </p>
                        </div>
                      </div>
                      <div class="flex flex-wrap gap-1.5">
                        <button hlmBtn variant="outline" size="sm" type="button" [disabled]="!f.canWave || busy() === f.userId + 'wave'" (click)="act(f, 'wave')"><ng-icon name="lucideHand" class="text-amber-600 dark:text-amber-400" /> {{ f.canWave ? 'Помахать' : 'Помахали' }}</button>
                        @if (f.pet) {
                          <button hlmBtn variant="outline" size="sm" type="button" [disabled]="!f.canTreat || busy() === f.userId + 'treat'" (click)="act(f, 'treat')"><ng-icon name="lucideCookie" class="text-orange-500 dark:text-orange-400" /> {{ f.canTreat ? 'Угостить' : 'Угостили' }}</button>
                        }
                        @if (!f.studiedToday) {
                          <button hlmBtn variant="outline" size="sm" type="button" [disabled]="!f.canNudge || busy() === f.userId + 'nudge'" (click)="act(f, 'nudge')"><ng-icon name="lucideBellRing" class="text-violet-600 dark:text-violet-400" /> {{ f.canNudge ? 'Напомнить' : 'Напомнили' }}</button>
                        }
                        <a hlmBtn variant="ghost" size="sm" [routerLink]="['/friends', f.userId]">В гости</a>
                      </div>
                    </li>
                  }
                </ul>
              }
            } @else {
              <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
            }
          }

          @case ('feed') {
            @if (feed.hasValue()) {
              <ul class="flex flex-col gap-2">
                @for (item of feed.value(); track item.id) {
                  <li hlmCard class="gap-2 px-4 py-3">
                    <div class="flex items-start gap-3">
                      @let st = feedStyle(item.kind);
                      <span class="flex size-10 shrink-0 items-center justify-center rounded-full" [class]="st.tone" aria-hidden="true"><ng-icon [name]="st.icon" size="20" /></span>
                      <div class="min-w-0 flex-1">
                        <p class="text-sm">
                          @if (item.userId === myId()) {
                            <b>Вы</b>
                          } @else {
                            <a [routerLink]="['/friends', item.userId]" class="font-semibold hover:underline">{{ item.nickname }}</a>
                          }
                          <span class="text-muted-foreground"> · {{ when(item.createdAt) }}</span>
                        </p>
                        <p>{{ text(item) }}</p>
                      </div>
                    </div>
                    <div class="flex flex-wrap items-center gap-1">
                      @for (r of reactions; track r.emoji) {
                        <button type="button" class="flex items-center gap-1 rounded-full border px-2.5 py-1 text-sm transition-colors disabled:opacity-60"
                                [class]="item.myReaction === r.emoji ? 'border-primary bg-primary/10' : 'hover:border-primary/50'"
                                [disabled]="item.userId === myId()" [attr.aria-label]="r.label" [title]="r.label"
                                [attr.aria-pressed]="item.myReaction === r.emoji" (click)="react(item, r.emoji)">
                          <ng-icon [name]="r.icon" size="16" [class]="r.color" />
                          @if (count(item, r.emoji) > 0) {
                            <span class="text-xs tabular-nums">{{ count(item, r.emoji) }}</span>
                          }
                        </button>
                      }
                    </div>
                  </li>
                } @empty {
                  <p class="text-muted-foreground text-sm">Здесь появятся успехи друзей: новые уровни питомцев, серии дней, усвоенные темы.</p>
                }
              </ul>
            } @else {
              <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
            }
          }

          @case ('alerts') {
            @if (requests.hasValue()) {
              @let r = requests.value();
              @if (r.incoming.length > 0) {
                <section hlmCard class="gap-2 py-4">
                  <h2 class="px-5 font-semibold">Зовут в друзья</h2>
                  <ul class="flex flex-col divide-y px-5">
                    @for (q of r.incoming; track q.id) {
                      <li class="flex flex-wrap items-center gap-2 py-2">
                        <span class="min-w-0 flex-1"><b>{{ q.nickname }}</b>
                          @if (q.pet; as pet) {
                            <span class="text-muted-foreground text-sm"> · {{ pet.name }}, ур. {{ pet.level }}</span>
                          }
                          @if (q.bio) {
                            <span class="text-muted-foreground block text-sm">{{ q.bio }}</span>
                          }
                        </span>
                        <button hlmBtn size="sm" type="button" (click)="accept(q.id)"><ng-icon name="lucideCheck" /> Дружить</button>
                        <button hlmBtn variant="ghost" size="sm" type="button" (click)="dropRequest(q.id)">Отклонить</button>
                      </li>
                    }
                  </ul>
                </section>
              }
              @if (r.outgoing.length > 0) {
                <section hlmCard class="gap-2 py-4">
                  <h2 class="px-5 font-semibold">Ждут ответа</h2>
                  <ul class="flex flex-col divide-y px-5">
                    @for (q of r.outgoing; track q.id) {
                      <li class="flex items-center gap-2 py-2">
                        <span class="flex-1">{{ q.nickname }}</span>
                        <button hlmBtn variant="ghost" size="sm" type="button" (click)="dropRequest(q.id)">Отменить</button>
                      </li>
                    }
                  </ul>
                </section>
              }
            }
            @if (notifications.hasValue()) {
              <ul class="flex flex-col gap-1">
                @for (n of notifications.value(); track n.id) {
                  <li class="flex items-start gap-2 rounded-2xl px-3 py-2" [class.bg-primary/5]="!n.read">
                    @let st = noteStyle(n.kind);
                    <span class="flex size-8 shrink-0 items-center justify-center rounded-full" [class]="st.tone" aria-hidden="true"><ng-icon [name]="st.icon" size="16" /></span>
                    <p class="min-w-0 flex-1 text-sm">{{ note(n) }} <span class="text-muted-foreground text-xs">· {{ when(n.createdAt) }}</span></p>
                  </li>
                } @empty {
                  <p class="text-muted-foreground text-sm">Уведомлений пока нет.</p>
                }
              </ul>
            }
          }

          @case ('find') {
            <section hlmCard class="gap-3 py-4">
              <div class="px-5">
                <h2 class="font-semibold">Позвать друга</h2>
                <p class="text-muted-foreground text-sm">
                  Отправьте ссылку. Когда друг зарегистрируется по ней, вы сразу станете друзьями, а у обоих питомцев появится
                  <b>медальон дружбы</b> — его не получить иначе.
                </p>
              </div>
              <div class="flex flex-col gap-2 px-5 sm:flex-row">
                <input hlmInput readonly class="h-11 flex-1 font-mono text-sm" [value]="link()" aria-label="Ссылка-приглашение" (focus)="$any($event.target).select()" />
                <button hlmBtn type="button" class="h-11" (click)="share()"><ng-icon name="lucideShare2" /> Поделиться</button>
                <button hlmBtn variant="outline" type="button" class="h-11" (click)="copy()"><ng-icon name="lucideCopy" /> Копировать</button>
              </div>
              <p class="text-muted-foreground px-5 text-xs">Друзей по ссылке: {{ profile.value().invited }}.</p>
            </section>

            <section hlmCard class="gap-3 py-4">
              <h2 class="px-5 font-semibold">Найти по нику</h2>
              <div class="relative px-5">
                <ng-icon name="lucideSearch" class="text-muted-foreground pointer-events-none absolute start-8.5 top-1/2 -translate-y-1/2" />
                <input hlmInput type="search" class="h-11 w-full ps-10" placeholder="Ник друга" aria-label="Ник друга" autocapitalize="none"
                       [ngModel]="query()" (ngModelChange)="onSearch($event)" />
              </div>
              <ul class="flex flex-col divide-y px-5">
                @for (p of results(); track p.userId) {
                  <li class="flex items-center gap-2 py-2">
                    <span class="min-w-0 flex-1">
                      <b>{{ p.nickname }}</b>
                      @if (p.pet; as pet) {
                        <span class="text-muted-foreground text-sm"> · {{ pet.name }}, ур. {{ pet.level }}</span>
                      }
                    </span>
                    @switch (p.relation) {
                      @case ('Friend') { <span class="text-muted-foreground text-sm">уже друзья</span> }
                      @case ('Outgoing') { <span class="text-muted-foreground text-sm">заявка отправлена</span> }
                      @default {
                        @if (p.canRequest) {
                          <button hlmBtn size="sm" type="button" (click)="request(p)"><ng-icon name="lucideUserPlus" /> {{ p.relation === 'Incoming' ? 'Принять' : 'Добавить' }}</button>
                        } @else {
                          <span class="text-muted-foreground text-sm">не принимает заявки</span>
                        }
                      }
                    }
                  </li>
                } @empty {
                  @if (query().trim().length >= 2 && !searching()) {
                    <li class="text-muted-foreground py-2 text-sm">Никого не нашли. Проверьте ник или отправьте ссылку-приглашение.</li>
                  }
                }
              </ul>
            </section>
          }

          @case ('profile') {
            <section hlmCard class="gap-3 py-5">
              <h2 class="px-5 font-semibold">Мой профиль</h2>
              <ng-container *ngTemplateOutlet="profileForm" />
            </section>
            @if (blocked.hasValue() && blocked.value().length > 0) {
              <section hlmCard class="gap-2 py-4">
                <h2 class="px-5 font-semibold">Заблокированы</h2>
                <ul class="flex flex-col divide-y px-5">
                  @for (b of blocked.value(); track b.userId) {
                    <li class="flex items-center gap-2 py-2">
                      <span class="flex-1">{{ b.nickname }}</span>
                      <button hlmBtn variant="ghost" size="sm" type="button" (click)="unblock(b.userId)">Разблокировать</button>
                    </li>
                  }
                </ul>
              </section>
            }
          }
        }
      }

      <ng-template #profileForm>
        <form class="flex flex-col gap-3 px-5" (ngSubmit)="saveProfile()">
          <label class="flex flex-col gap-1 text-sm font-medium">
            Ник
            <input hlmInput name="nickname" class="h-11 font-normal" autocapitalize="none" autocomplete="off" maxlength="21" placeholder="owl_fan"
                   [(ngModel)]="nickname" />
          </label>
          <label class="flex flex-col gap-1 text-sm font-medium">
            О себе <span class="text-muted-foreground font-normal">(необязательно)</span>
            <textarea hlmTextarea name="bio" rows="2" maxlength="160" class="font-normal" placeholder="Учу английский для путешествий" [(ngModel)]="bio"></textarea>
          </label>
          <label class="flex items-start gap-2 text-sm"><input type="checkbox" name="searchable" class="accent-primary mt-1 size-4" [(ngModel)]="searchable" /> Меня можно найти по нику</label>
          <label class="flex items-start gap-2 text-sm"><input type="checkbox" name="allowRequests" class="accent-primary mt-1 size-4" [(ngModel)]="allowRequests" /> Принимать заявки в друзья</label>
          <label class="flex items-start gap-2 text-sm"><input type="checkbox" name="showActivity" class="accent-primary mt-1 size-4" [(ngModel)]="showActivity" /> Друзья видят мои успехи в ленте и статистику</label>
          @if (formError(); as message) {
            <app-error-alert [message]="message" />
          }
          <button hlmBtn type="submit" class="h-11 self-start" [disabled]="saving()">
            @if (saving()) { <hlm-spinner aria-label="Сохраняем" /> }
            Сохранить
          </button>
        </form>
      </ng-template>
    </div>
  `,
})
export class FriendsPage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly petStore = inject(PetStore);
  protected readonly badge = inject(SocialBadge);

  /** Вкладка из адреса (?tab=feed). */
  readonly tabParam = input<string | undefined>(undefined, { alias: 'tab' });
  protected readonly tab = computed<Tab>(() => (TABS.some((t) => t.key === this.tabParam()) ? (this.tabParam() as Tab) : 'friends'));
  protected readonly tabs = TABS;
  protected readonly reactions = REACTIONS;
  protected feedStyle = (kind: string | null | undefined) => FEED_STYLE[kind ?? ''] ?? FALLBACK_STYLE;
  protected noteStyle = (kind: string | null | undefined) => NOTIFICATION_STYLE[kind ?? ''] ?? FALLBACK_STYLE;
  protected readonly num = (v: number | string | null | undefined) => Number(v ?? 0);

  protected readonly profile = resource({ loader: () => this.api.invoke(getMySocialProfile) });
  private readonly hasNick = computed(() => !!this.profile.value()?.nickname);
  protected readonly friends = resource({ params: () => (this.hasNick() ? {} : undefined), loader: () => this.api.invoke(listFriends) });
  protected readonly requests = resource({ params: () => (this.hasNick() ? {} : undefined), loader: () => this.api.invoke(listFriendRequests) });
  protected readonly feed = resource({ params: () => (this.hasNick() && this.tab() === 'feed' ? {} : undefined), loader: () => this.api.invoke(getFriendsFeed) });
  protected readonly notifications = resource({
    params: () => (this.hasNick() && this.tab() === 'alerts' ? {} : undefined),
    loader: () => this.api.invoke(listNotifications),
  });
  protected readonly blocked = resource({ params: () => (this.hasNick() && this.tab() === 'profile' ? {} : undefined), loader: () => this.api.invoke(listBlockedUsers) });

  protected nickname = '';
  protected bio = '';
  protected searchable = true;
  protected allowRequests = true;
  protected showActivity = true;
  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly busy = signal<string | null>(null);

  protected readonly query = signal('');
  protected readonly results = signal<PublicProfileDto[]>([]);
  protected readonly searching = signal(false);
  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly myId = computed(() => this.profile.value()?.userId ?? null);
  protected readonly link = computed(() => inviteUrl(this.profile.value()?.nickname ?? ''));

  protected readonly yard = computed<YardPet[]>(() => {
    const list: YardPet[] = [];
    const mine = this.petStore.pet();
    if (mine) {
      list.push({
        key: 'me',
        nickname: 'Вы',
        petName: mine.name,
        species: toSpecies(mine.species),
        palette: mine.palette,
        accessory: mine.accessory ?? null,
        stage: stageOf(mine),
        mood: baseMood(mine),
        active: mine.studiedToday,
        link: ['/pet'],
      });
    }
    for (const f of this.friends.value() ?? []) {
      if (!f.pet) continue;
      list.push({
        key: f.userId,
        nickname: f.nickname,
        petName: f.pet.name,
        species: toSpecies(f.pet.species),
        palette: f.pet.palette,
        accessory: f.pet.accessory ?? null,
        stage: friendStage(f.pet),
        mood: friendMood(f.pet, f.studiedToday),
        active: f.studiedToday,
        link: ['/friends', f.userId],
      });
    }
    return list;
  });

  constructor() {
    if (this.petStore.pet() === undefined) void this.petStore.load();
    effect(() => {
      const p = this.profile.value();
      if (!p) return;
      untracked(() => {
        this.nickname = p.nickname ?? '';
        this.bio = p.bio;
        this.searchable = p.searchable;
        this.allowRequests = p.allowRequests;
        this.showActivity = p.showActivity;
      });
    });
    // Открыли уведомления — считаем прочитанными.
    effect(() => {
      if (this.notifications.hasValue() && this.notifications.value().some((n) => !n.read)) {
        untracked(() => void this.api.invoke(markNotificationsRead).then(() => this.badge.refresh()));
      }
    });
  }

  protected go(tab: Tab): void {
    void this.router.navigate([], { queryParams: { tab: tab === 'friends' ? null : tab }, replaceUrl: true });
  }

  protected species = toSpecies;
  protected stage = friendStage;
  protected mood(f: FriendDto) {
    return friendMood(f.pet!, f.studiedToday);
  }
  protected text = feedText;
  protected note = notificationText;
  protected when = (iso: string) => ago(iso);
  protected count(item: FeedItemDto, emoji: string): number {
    return Number(item.reactions.find((r) => r.emoji === emoji)?.count ?? 0);
  }

  protected async saveProfile(): Promise<void> {
    this.saving.set(true);
    this.formError.set(null);
    try {
      const saved = await this.api.invoke(saveMySocialProfile, {
        body: { nickname: this.nickname, bio: this.bio || null, searchable: this.searchable, allowRequests: this.allowRequests, showActivity: this.showActivity },
      });
      this.profile.set(saved);
      toast.success('Профиль сохранён');
    } catch (e) {
      this.formError.set(problemMessage(e, 'Не удалось сохранить профиль.'));
    } finally {
      this.saving.set(false);
    }
  }

  protected async act(f: FriendDto, action: 'wave' | 'treat' | 'nudge'): Promise<void> {
    this.busy.set(f.userId + action);
    try {
      const fn = action === 'wave' ? waveToFriend : action === 'treat' ? treatFriendPet : nudgeFriend;
      const result = await this.api.invoke(fn, { id: f.userId });
      toast.success(result.message);
      this.friends.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    } finally {
      this.busy.set(null);
    }
  }

  protected async react(item: FeedItemDto, emoji: string): Promise<void> {
    try {
      if (item.myReaction === emoji) await this.api.invoke(removeFeedReaction, { id: item.id });
      else await this.api.invoke(reactToFeedItem, { id: item.id, body: { emoji } });
      this.feed.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    }
  }

  protected async accept(id: string): Promise<void> {
    try {
      await this.api.invoke(acceptFriendRequest, { id });
      toast.success('Теперь вы друзья!');
      this.requests.reload();
      this.friends.reload();
      void this.badge.refresh();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    }
  }

  protected async dropRequest(id: string): Promise<void> {
    try {
      await this.api.invoke(deleteFriendRequest, { id });
      this.requests.reload();
      void this.badge.refresh();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    }
  }

  protected async unblock(userId: string): Promise<void> {
    await this.api.invoke(unblockUser, { id: userId });
    this.blocked.reload();
  }

  protected onSearch(text: string): void {
    this.query.set(text);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => void this.search(), 300);
  }

  private async search(): Promise<void> {
    const q = this.query().trim();
    if (q.length < 2) {
      this.results.set([]);
      return;
    }
    this.searching.set(true);
    try {
      this.results.set(await this.api.invoke(searchPeople, { q }));
    } finally {
      this.searching.set(false);
    }
  }

  protected async request(p: PublicProfileDto): Promise<void> {
    try {
      const result = await this.api.invoke(sendFriendRequest, { body: { nickname: p.nickname } });
      toast.success(result.message);
      await this.search();
      if (result.accepted) this.friends.reload();
      this.requests.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось отправить заявку.'));
    }
  }

  protected async share(): Promise<void> {
    const url = this.link();
    const text = 'Учу английский в Owlish — присоединяйся! У наших питомцев будут медальоны дружбы 🐾';
    if (navigator.share) {
      try {
        await navigator.share({ title: 'Owlish', text, url });
        return;
      } catch {
        // отменили — ничего страшного
        return;
      }
    }
    await this.copy();
  }

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.link());
      toast.success('Ссылка скопирована');
    } catch {
      toast.error('Не удалось скопировать — выделите ссылку и скопируйте вручную.');
    }
  }
}
