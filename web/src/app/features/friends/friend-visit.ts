import { ChangeDetectionStrategy, Component, computed, inject, input, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { blockUser, getFriend, nudgeFriend, removeFriend, treatFriendPet, waveToFriend } from '../../core/api/functions';
import { problemMessage } from '../../core/http/problem';
import { ConfirmDelete } from '../../shared/confirm-delete';
import { ErrorAlert } from '../../shared/error-alert';
import { SPECIES_LABELS, toSpecies } from '../pet/pet-art';
import { isNight } from '../pet/pet-store';
import { PetRoom } from '../pet/pet-room';
import { PetView } from '../pet/pet-view';
import { FALLBACK_STYLE, FEED_STYLE, ago, feedText, friendMood, friendStage, lucideBellRing, lucideCookie, lucideEgg, lucideHand, lucideStar, lucideFlame, lucideBookOpen, lucideGraduationCap, lucideHandshake, lucidePartyPopper, lucideSparkles } from './friends-labels';

/** В гостях у друга (/friends/:id): его питомец в своей комнате, успехи, дела для друга. */
@Component({
  selector: 'app-friend-visit',
  imports: [RouterLink, NgIcon, ErrorAlert, ConfirmDelete, PetRoom, PetView, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideArrowLeft, lucideBellRing, lucideCookie, lucideEgg, lucideHand, lucideStar, lucideFlame, lucideBookOpen, lucideGraduationCap, lucideHandshake, lucidePartyPopper, lucideSparkles })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <a hlmBtn variant="ghost" size="sm" routerLink="/friends" class="self-start">
        <ng-icon name="lucideArrowLeft" />
        Друзья
      </a>

      @if (details.error()) {
        <app-error-alert [message]="error()" />
      } @else if (details.hasValue()) {
        @let d = details.value();
        @let f = d.friend;
        <div>
          <h1 class="text-2xl font-semibold tracking-tight">В гостях у {{ f.nickname }}</h1>
          @if (f.bio) {
            <p class="text-muted-foreground text-sm">{{ f.bio }}</p>
          }
        </div>

        @if (f.pet; as pet) {
          <section class="relative overflow-hidden rounded-3xl border" [attr.aria-label]="'Комната питомца ' + pet.name">
            <app-pet-room [decor]="pet.decor" [night]="night" [label]="'Комната питомца ' + pet.name" />
            <div class="absolute inset-x-0 bottom-[4%] flex flex-col items-center">
              <div class="bg-card text-card-foreground mb-1 rounded-2xl border px-4 py-2 text-center text-sm shadow-sm">
                <b translate="no">{{ pet.name }}</b> · {{ speciesLabels[species(pet.species)] }}, уровень {{ pet.level }}
                <span class="text-muted-foreground block text-xs">{{ f.studiedToday ? 'Хозяин сегодня занимался — питомец доволен' : 'Сегодня занятий ещё не было' }}</span>
              </div>
              <div class="relative w-[38%] max-w-60 min-w-36">
                <app-pet-view plain [species]="species(pet.species)" [palette]="pet.palette" [accessory]="pet.accessory"
                              [stage]="stage(pet)" [mood]="mood()" [label]="pet.name" (patted)="pat()" />
              </div>
            </div>
          </section>
        } @else {
          <section hlmCard class="items-center px-5 py-8 text-center">
            <span class="bg-muted text-muted-foreground flex size-14 items-center justify-center rounded-full" aria-hidden="true"><ng-icon name="lucideEgg" size="28" /></span>
            <p class="text-muted-foreground text-sm">У {{ f.nickname }} пока нет питомца.</p>
          </section>
        }

        <div class="flex flex-wrap gap-2">
          <button hlmBtn variant="outline" type="button" class="h-11" [disabled]="!f.canWave || busy()" (click)="act('wave')"><ng-icon name="lucideHand" class="text-amber-600 dark:text-amber-400" /> {{ f.canWave ? 'Помахать' : 'Сегодня уже помахали' }}</button>
          @if (f.pet) {
            <button hlmBtn variant="outline" type="button" class="h-11" [disabled]="!f.canTreat || busy()" (click)="act('treat')"><ng-icon name="lucideCookie" class="text-orange-500 dark:text-orange-400" /> {{ f.canTreat ? 'Угостить' : 'Сегодня уже угостили' }}</button>
          }
          @if (!f.studiedToday) {
            <button hlmBtn variant="outline" type="button" class="h-11" [disabled]="!f.canNudge || busy()" (click)="act('nudge')"><ng-icon name="lucideBellRing" class="text-violet-600 dark:text-violet-400" /> {{ f.canNudge ? 'Напомнить о занятии' : 'Уже напомнили' }}</button>
          }
        </div>

        @if (d.stats; as s) {
          <section class="grid grid-cols-2 gap-2 sm:grid-cols-4">
            <div hlmCard class="items-center gap-0 py-3"><span class="text-2xl font-semibold tabular-nums">{{ s.streak }}</span><span class="text-muted-foreground text-xs">дней подряд</span></div>
            <div hlmCard class="items-center gap-0 py-3"><span class="text-2xl font-semibold tabular-nums">{{ s.wordsAdded }}</span><span class="text-muted-foreground text-xs">слов добавлено</span></div>
            <div hlmCard class="items-center gap-0 py-3"><span class="text-2xl font-semibold tabular-nums">{{ s.lessonsCompleted }}</span><span class="text-muted-foreground text-xs">занятий</span></div>
            <div hlmCard class="items-center gap-0 py-3"><span class="text-2xl font-semibold tabular-nums">{{ s.petLevel }}</span><span class="text-muted-foreground text-xs">уровень питомца</span></div>
          </section>
        }

        @if (d.recent.length > 0) {
          <section hlmCard class="gap-2 py-4">
            <h2 class="px-5 font-semibold">Недавние успехи</h2>
            <ul class="flex flex-col divide-y px-5">
              @for (item of d.recent; track item.id) {
                <li class="flex items-start gap-2 py-2 text-sm">
                  @let st = feedStyle(item.kind);
                  <span class="flex size-7 shrink-0 items-center justify-center rounded-full" [class]="st.tone" aria-hidden="true"><ng-icon [name]="st.icon" size="14" /></span>
                  <span class="flex-1">{{ text(item) }}</span>
                  <span class="text-muted-foreground text-xs">{{ when(item.createdAt) }}</span>
                </li>
              }
            </ul>
          </section>
        }

        <div class="flex flex-wrap gap-2 border-t pt-4">
          <app-confirm-delete label="Удалить из друзей" [title]="'Удалить ' + f.nickname + ' из друзей?'"
                              description="Можно будет снова отправить заявку." (confirmed)="remove()" />
          <app-confirm-delete label="Заблокировать" [title]="'Заблокировать ' + f.nickname + '?'"
                              description="Дружба закончится, и этот человек не сможет найти вас, позвать в друзья или что-то отправить. Разблокировать можно в своём профиле на странице друзей."
                              (confirmed)="block()" />
        </div>
      } @else {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      }
    </div>
  `,
})
export class FriendVisit {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  readonly id = input.required<string>();

  protected readonly details = resource({ params: () => ({ id: this.id() }), loader: ({ params }) => this.api.invoke(getFriend, params) });
  protected readonly error = computed(() => problemMessage(this.details.error(), 'Не удалось открыть страницу друга.'));
  protected readonly busy = signal(false);
  private readonly petted = signal(false);
  protected readonly night = isNight();
  protected readonly speciesLabels = SPECIES_LABELS;
  protected feedStyle = (kind: string | null | undefined) => FEED_STYLE[kind ?? ''] ?? FALLBACK_STYLE;
  protected species = toSpecies;
  protected stage = friendStage;
  protected text = feedText;
  protected when = (iso: string) => ago(iso);

  protected readonly mood = computed(() => {
    const f = this.details.value()?.friend;
    if (!f?.pet) return 'idle';
    return this.petted() ? 'happy' : friendMood(f.pet, f.studiedToday);
  });

  protected pat(): void {
    this.petted.set(true);
    setTimeout(() => this.petted.set(false), 1600);
  }

  protected async act(action: 'wave' | 'treat' | 'nudge'): Promise<void> {
    this.busy.set(true);
    try {
      const fn = action === 'wave' ? waveToFriend : action === 'treat' ? treatFriendPet : nudgeFriend;
      const result = await this.api.invoke(fn, { id: this.id() });
      toast.success(result.message);
      if (action === 'treat') this.pat();
      this.details.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async remove(): Promise<void> {
    try {
      await this.api.invoke(removeFriend, { id: this.id() });
      toast.success('Удалено из друзей');
      await this.router.navigate(['/friends']);
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    }
  }

  protected async block(): Promise<void> {
    try {
      await this.api.invoke(blockUser, { id: this.id() });
      toast.success('Заблокировано');
      await this.router.navigate(['/friends']);
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось.'));
    }
  }
}
