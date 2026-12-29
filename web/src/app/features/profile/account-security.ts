import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleAlert, lucideCircleCheck, lucideKeyRound } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { changePassword } from '../../core/api/fn/auth/change-password';
import { AuthService } from '../../core/auth/auth.service';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';
import { AccountEmail } from './account-email';
import { PASSWORD_HINT, passwordValidators, passwordsMatch } from '../auth/password-rules';

/** Профиль → аккаунт: подтверждена ли почта, смена почты и пароля (нужен текущий). */
@Component({
  selector: 'app-account-security',
  imports: [ReactiveFormsModule, RouterLink, NgIcon, ErrorAlert, AccountEmail, HlmButtonImports, HlmFieldImports, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideCircleAlert, lucideCircleCheck, lucideKeyRound })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      @if (auth.emailConfirmed()) {
        <p class="text-success flex items-center gap-1.5 text-sm"><ng-icon name="lucideCircleCheck" /> Почта подтверждена</p>
      } @else {
        <div class="flex flex-wrap items-center gap-2 text-sm">
          <span class="flex items-center gap-1.5 text-amber-600 dark:text-amber-400"><ng-icon name="lucideCircleAlert" /> Почта не подтверждена</span>
          <a hlmBtn size="sm" variant="outline" routerLink="/confirm-email">Подтвердить</a>
        </div>
      }

      <app-account-email class="block" />

      @if (!open()) {
        <button hlmBtn variant="outline" type="button" class="self-start" (click)="open.set(true)"><ng-icon name="lucideKeyRound" /> Сменить пароль</button>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate class="rounded-2xl border p-4">
          <div hlmFieldGroup>
            <div hlmField>
              <label hlmFieldLabel for="current">Текущий пароль</label>
              <input hlmInput id="current" type="password" formControlName="current" autocomplete="current-password" class="h-11" />
              <hlm-field-error>Введите текущий пароль</hlm-field-error>
            </div>
            <div hlmField>
              <label hlmFieldLabel for="new-password">Новый пароль</label>
              <input hlmInput id="new-password" type="password" formControlName="password" autocomplete="new-password" class="h-11" />
              <p hlmFieldDescription>{{ passwordHint }}</p>
              <hlm-field-error>Пароль не подходит под правила</hlm-field-error>
            </div>
            <div hlmField>
              <label hlmFieldLabel for="confirm-password">Новый пароль ещё раз</label>
              <input hlmInput id="confirm-password" type="password" formControlName="confirm" autocomplete="new-password" class="h-11" />
              @if (form.controls.confirm.touched && form.hasError('passwordsMismatch')) {
                <hlm-field-error forceShow>Пароли не совпадают</hlm-field-error>
              }
            </div>
            @if (error(); as message) {
              <app-error-alert [message]="message" />
            }
            <p class="text-muted-foreground text-xs">На других устройствах придётся войти заново.</p>
            <div class="flex flex-wrap gap-2">
              <button hlmBtn type="submit" class="h-11" [disabled]="saving()">
                @if (saving()) {
                  <hlm-spinner aria-label="Сохраняем" />
                }
                Сохранить пароль
              </button>
              <button hlmBtn variant="ghost" type="button" class="h-11" (click)="cancel()">Отмена</button>
            </div>
            <a routerLink="/forgot-password" [queryParams]="{ email: auth.user()?.email }" class="text-primary text-sm underline-offset-4 hover:underline">Не помню текущий пароль</a>
          </div>
        </form>
      }
    </div>
  `,
})
export class AccountSecurity {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);

  protected readonly passwordHint = PASSWORD_HINT;
  protected readonly open = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group(
    {
      current: ['', [Validators.required, Validators.maxLength(128)]],
      password: ['', passwordValidators],
      confirm: ['', Validators.required],
    },
    { validators: passwordsMatch },
  );

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { current, password } = this.form.getRawValue();
    this.saving.set(true);
    this.error.set(null);
    try {
      this.auth.setSession(await this.api.invoke(changePassword, { body: { currentPassword: current, newPassword: password } }));
      toast.success('Пароль изменён', { description: 'На других устройствах нужно будет войти заново.' });
      this.cancel();
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось сменить пароль.'));
    } finally {
      this.saving.set(false);
    }
  }

  protected cancel(): void {
    this.form.reset();
    this.error.set(null);
    this.open.set(false);
  }
}
