import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleCheck, lucideMail } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { confirmEmail } from '../../../core/api/fn/auth/confirm-email';
import { resendConfirmationCode } from '../../../core/api/fn/auth/resend-confirmation-code';
import { AuthService } from '../../../core/auth/auth.service';
import { problemMessage } from '../../../core/http/problem';
import { ErrorAlert } from '../../../shared/error-alert';
import { onlyCode, resendTimer } from '../email-code';

/**
 * Подтверждение почты (/confirm-email): код из письма после регистрации. Можно отложить — тогда сверху
 * останется напоминание; подтверждённая почта нужна, чтобы восстановить пароль.
 */
@Component({
  selector: 'app-confirm-email',
  imports: [FormsModule, RouterLink, NgIcon, ErrorAlert, HlmButtonImports, HlmCardImports, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideCircleCheck, lucideMail })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mx-auto w-full max-w-sm sm:pt-6">
      <section hlmCard>
        <div hlmCardHeader class="items-center text-center">
          <span class="bg-primary/10 text-primary mb-2 flex size-14 items-center justify-center rounded-2xl text-2xl">
            <ng-icon [name]="done() ? 'lucideCircleCheck' : 'lucideMail'" />
          </span>
          <h1 hlmCardTitle class="text-xl">{{ done() ? 'Почта подтверждена' : 'Подтвердите почту' }}</h1>
          @if (!done()) {
            @if (sent()) {
              <p hlmCardDescription>Мы отправили 6-значный код на <b class="text-foreground">{{ email() }}</b>. Если письма нет — проверьте «Спам».</p>
            } @else {
              <p hlmCardDescription>Пришлём 6-значный код на <b class="text-foreground">{{ email() }}</b>. Код из прошлого письма тоже подойдёт, если он ещё действует.</p>
            }
          }
        </div>
        <div hlmCardContent>
          @if (done()) {
            <a hlmBtn class="h-11 w-full" [routerLink]="nextUrl()" [queryParams]="nextParams()">Продолжить</a>
          } @else {
            <form class="flex flex-col gap-3" (ngSubmit)="submit()">
              <input hlmInput name="code" class="h-14 text-center font-mono text-2xl tracking-[0.5em]" inputmode="numeric"
                     autocomplete="one-time-code" maxlength="12" aria-label="Код из письма" placeholder="••••••"
                     [ngModel]="code()" (ngModelChange)="code.set(onlyCode($event))" />
              @if (error(); as message) {
                <app-error-alert [message]="message" />
              }
              <button hlmBtn type="submit" class="h-11 w-full" [disabled]="code().length !== 6 || busy()">
                @if (busy()) {
                  <hlm-spinner aria-label="Проверяем" />
                }
                Подтвердить
              </button>
            </form>
            <div class="mt-4 flex flex-col items-center gap-2 text-sm">
              @if (timer.left() > 0) {
                <p class="text-muted-foreground tabular-nums">Отправить код ещё раз можно через {{ timer.left() }} с</p>
              } @else {
                <button hlmBtn [variant]="sent() ? 'ghost' : 'default'" size="sm" type="button" [disabled]="resending()" (click)="resend()">
                  {{ sent() ? 'Отправить код ещё раз' : 'Отправить код' }}
                </button>
              }
              <a class="text-muted-foreground hover:text-foreground underline-offset-4 hover:underline" [routerLink]="nextUrl()" [queryParams]="nextParams()">Подтвержу позже</a>
            </div>
          }
        </div>
      </section>
    </div>
  `,
})
export class ConfirmEmail {
  private readonly api = inject(Api);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** ?welcome=1 — пришли сразу после регистрации: дальше — профиль и цели. */
  readonly welcome = input<string>();

  protected readonly email = computed(() => this.auth.user()?.email ?? '');
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  protected readonly resending = signal(false);
  /** Письмо с кодом ушло: сразу после регистрации или по кнопке. */
  protected readonly sent = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly done = computed(() => this.auth.emailConfirmed());
  protected readonly nextUrl = computed(() => (this.welcome() ? '/profile' : '/'));
  protected readonly nextParams = computed(() => (this.welcome() ? { welcome: 1 } : {}));
  protected readonly timer = resendTimer(inject(DestroyRef), 0);
  protected readonly onlyCode = onlyCode;

  ngOnInit(): void {
    // Сразу после регистрации письмо только что ушло — повтор не раньше чем через минуту.
    if (this.welcome()) {
      this.sent.set(true);
      this.timer.restart();
    }
  }

  protected async submit(): Promise<void> {
    if (this.code().length !== 6) return;
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.api.invoke(confirmEmail, { body: { code: this.code() } });
      this.auth.markEmailConfirmed();
      toast.success('Почта подтверждена!');
      if (this.welcome()) await this.router.navigate(['/profile'], { queryParams: { welcome: 1 } });
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось проверить код.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async resend(): Promise<void> {
    this.resending.set(true);
    this.error.set(null);
    try {
      await this.api.invoke(resendConfirmationCode);
      this.timer.restart();
      this.sent.set(true);
      toast.success('Код отправлен');
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось отправить письмо.'));
    } finally {
      this.resending.set(false);
    }
  }
}
