import { ChangeDetectionStrategy, Component, computed, inject, input, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { acceptInvite, getInviteInfo, getMySocialProfile, getPublicProfile, sendFriendRequest } from '../../core/api/functions';
import { AuthService } from '../../core/auth/auth.service';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { rememberInvite } from '../../shared/invite';
import { toSpecies } from '../pet/pet-art';
import { PetView } from '../pet/pet-view';
import { friendStage, lucideMedal } from './friends-labels';

/**
 * Ссылка-приглашение (/u/:nickname). Гостю — «вас зовёт друг» и регистрация (ник запоминается, после регистрации
 * приглашение принимается само). Новичку в первую неделю — «принять приглашение», остальным — заявка в друзья.
 */
@Component({
  selector: 'app-invite-page',
  imports: [RouterLink, NgIcon, ErrorAlert, PetView, HlmButtonImports, HlmCardImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideMedal })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mx-auto flex max-w-md flex-col gap-4">
      @if (info.error()) {
        <app-error-alert message="Такой ссылки нет — возможно, друг сменил ник. Попросите прислать новую." />
        <a hlmBtn routerLink="/" class="h-11">На главную</a>
      } @else if (info.hasValue()) {
        @let i = info.value();
        <section hlmCard class="items-center gap-3 px-5 py-6 text-center">
          @if (i.pet; as pet) {
            <app-pet-view plain [interactive]="false" [species]="species(pet.species)" [palette]="pet.palette" [accessory]="pet.accessory"
                          [stage]="stage(pet)" mood="happy" class="block w-40" />
          } @else {
            <img src="icons/logo-64.png" alt="" width="64" height="64" class="size-16 rounded-2xl" />
          }
          <h1 class="text-2xl font-semibold tracking-tight">{{ i.nickname }} зовёт вас в Owlish</h1>
          @if (i.bio) {
            <p class="text-muted-foreground text-sm">«{{ i.bio }}»</p>
          }
          <p class="text-sm">
            Учите английский вместе: слова, грамматика и чтение по 10–15 минут в день, свой питомец, который растёт от занятий.
            @if (i.pet; as pet) {
              {{ pet.name }} уже ждёт друзей во дворе.
            }
          </p>
          <p class="flex items-start gap-2 rounded-2xl bg-amber-100/70 px-4 py-2 text-start text-sm dark:bg-amber-400/10">
            <ng-icon name="lucideMedal" size="20" class="mt-0.5 shrink-0 text-amber-600 dark:text-amber-300" />
            <span>Придёте по этой ссылке — у вашего питомца и у питомца {{ i.nickname }} появится <b>медальон дружбы</b>.</span>
          </p>

          @if (!auth.isAuthenticated()) {
            <a hlmBtn routerLink="/register" class="h-11 w-full" (click)="remember()">Зарегистрироваться</a>
            <a hlmBtn variant="ghost" routerLink="/login" [queryParams]="{ returnUrl: '/u/' + i.nickname }" class="w-full">У меня уже есть аккаунт</a>
          } @else if (me.hasValue()) {
            @let m = me.value();
            @if (m.nickname && m.nickname.toLowerCase() === i.nickname.toLowerCase()) {
              <p class="text-muted-foreground text-sm">Это ваша ссылка — отправьте её друзьям.</p>
              <a hlmBtn routerLink="/friends" [queryParams]="{ tab: 'find' }" class="h-11 w-full">Позвать друзей</a>
            } @else if (m.canAcceptInvite) {
              <button hlmBtn type="button" class="h-11 w-full" [disabled]="busy()" (click)="accept()">Принять приглашение</button>
            } @else if (profile.hasValue()) {
              @switch (profile.value().relation) {
                @case ('Friend') {
                  <a hlmBtn [routerLink]="['/friends', profile.value().userId]" class="h-11 w-full">Вы уже друзья — в гости</a>
                }
                @case ('Outgoing') {
                  <p class="text-muted-foreground text-sm">Заявка отправлена — ждём ответа.</p>
                }
                @default {
                  @if (profile.value().canRequest) {
                    <button hlmBtn type="button" class="h-11 w-full" [disabled]="busy()" (click)="request()">Добавить в друзья</button>
                  } @else {
                    <p class="text-muted-foreground text-sm">{{ i.nickname }} сейчас не принимает заявки.</p>
                  }
                }
              }
            } @else if (!m.nickname) {
              <p class="text-muted-foreground text-sm">Чтобы добавить в друзья, придумайте себе ник.</p>
              <a hlmBtn routerLink="/friends" class="h-11 w-full">Придумать ник</a>
            }
          }
        </section>
      } @else {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      }
    </div>
  `,
})
export class InvitePage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  readonly nickname = input.required<string>();

  protected readonly info = resource({ params: () => ({ nickname: this.nickname() }), loader: ({ params }) => this.api.invoke(getInviteInfo, params) });
  protected readonly me = resource({
    params: () => (this.auth.isAuthenticated() ? {} : undefined),
    loader: () => this.api.invoke(getMySocialProfile),
  });
  private readonly canQueryProfile = computed(() => !!this.me.value()?.nickname && !this.me.value()?.canAcceptInvite);
  protected readonly profile = resource({
    params: () => (this.canQueryProfile() ? { nickname: this.nickname() } : undefined),
    loader: ({ params }) => this.api.invoke(getPublicProfile, params),
  });
  protected readonly busy = signal(false);
  protected species = toSpecies;
  protected stage = friendStage;

  protected remember(): void {
    rememberInvite(this.nickname());
  }

  protected async accept(): Promise<void> {
    this.busy.set(true);
    try {
      const result = await this.api.invoke(acceptInvite, { body: { nickname: this.nickname() } });
      toast.success(result.message);
      await this.router.navigate(['/friends']);
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось принять приглашение.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async request(): Promise<void> {
    this.busy.set(true);
    try {
      const result = await this.api.invoke(sendFriendRequest, { body: { nickname: this.nickname() } });
      toast.success(result.message);
      this.profile.reload();
    } catch (e) {
      toast.error(problemMessage(e, 'Не получилось отправить заявку.'));
    } finally {
      this.busy.set(false);
    }
  }
}
