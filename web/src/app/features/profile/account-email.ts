import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideMail } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { confirmEmailChange } from '../../core/api/fn/auth/confirm-email-change';
import { requestEmailChange } from '../../core/api/fn/auth/request-email-change';
import { AuthService } from '../../core/auth/auth.service';
import { problemMessage } from '../../core/http/problem';
import { ErrorAlert } from '../../shared/error-alert';

/**
 * Профиль → аккаунт: смена почты. Шаг 1 — новый адрес и текущий пароль, на новый адрес уходит код;
 * шаг 2 — код из письма. После смены остальные устройства выходят, на старую почту приходит уведомление.
 */
@Component({
  selector: 'app-account-email',
  imports: [ReactiveFormsModule, NgIcon, ErrorAlert, HlmButtonImports, HlmFieldImports, HlmInputImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideMail })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (step() === 'closed') {
      <button hlmBtn variant="outline" type="button" (click)="step.set('email')"><ng-icon name="lucideMail" /> Сменить почту</button>
    } @else if (step() === 'email') {
      <form [formGroup]="form" (ngSubmit)="send()" novalidate class="rounded-2xl border p-4">
        <div hlmFieldGroup>
          <p class="text-muted-foreground text-sm">Сейчас: <b class="text-foreground break-all">{{ auth.user()?.email }}</b></p>
          <div hlmField>
            <label hlmFieldLabel for="new-email">Новая почта</label>
            <input hlmInput id="new-email" type="email" formControlName="email" autocomplete="email" class="h-11" />
            <hlm-field-error>Введите адрес почты</hlm-field-error>
          </div>
          <div hlmField>
            <label hlmFieldLabel for="email-password">Текущий пароль</label>
            <input hlmInput id="email-password" type="password" formControlName="password" autocomplete="current-password" class="h-11" />
            <hlm-field-error>Введите текущий пароль</hlm-field-error>
          </div>
          @if (error(); as message) {
            <app-error-alert [message]="message" />
          }
          <p class="text-muted-foreground text-xs">На новую почту придёт код. Почта сменится, когда вы его введёте.</p>
          <div class="flex flex-wrap gap-2">
            <button hlmBtn type="submit" class="h-11" [disabled]="busy()">
              @if (busy()) {
                <hlm-spinner aria-label="Отправляем" />
              }
              Получить код
            </button>
            <button hlmBtn variant="ghost" type="button" class="h-11" (click)="cancel()">Отмена</button>
          </div>
        </div>
      </form>
    } @else {
      <form [formGroup]="codeForm" (ngSubmit)="confirm()" novalidate class="rounded-2xl border p-4">
        <div hlmFieldGroup>
          <p class="text-sm">Мы отправили код на <b class="break-all">{{ form.controls.email.value }}</b>. Код действует 15 минут.</p>
          <div hlmField>
            <label hlmFieldLabel for="email-code">Код из письма</label>
            <input hlmInput id="email-code" formControlName="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" class="h-11 max-w-40 font-mono tracking-widest" />
            <hlm-field-error>Код — 6 цифр из письма</hlm-field-error>
          </div>
          @if (error(); as message) {
            <app-error-alert [message]="message" />
          }
          <p class="text-muted-foreground text-xs">Письма нет — проверьте «Спам». На других устройствах после смены нужно будет войти заново.</p>
          <div class="flex flex-wrap gap-2">
            <button hlmBtn type="submit" class="h-11" [disabled]="busy()">
              @if (busy()) {
                <hlm-spinner aria-label="Проверяем" />
              }
              Сменить почту
            </button>
            <button hlmBtn variant="ghost" type="button" class="h-11" [disabled]="busy()" (click)="send()">Отправить код ещё раз</button>
            <button hlmBtn variant="ghost" type="button" class="h-11" (click)="cancel()">Отмена</button>
          </div>
        </div>
      </form>
    }
  `,
})
export class AccountEmail {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly step = signal<'closed' | 'email' | 'code'>('closed');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = this.fb.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });
  protected readonly codeForm = this.fb.group({
    code: ['', [Validators.required, Validators.pattern(/^\s*\d{6}\s*$/)]],
  });

  protected async send(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { email, password } = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.api.invoke(requestEmailChange, { body: { newEmail: email.trim(), currentPassword: password } });
      if (this.step() === 'code') toast.success('Код отправлен ещё раз');
      this.step.set('code');
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось отправить код.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async confirm(): Promise<void> {
    if (this.codeForm.invalid) {
      this.codeForm.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      this.auth.setSession(await this.api.invoke(confirmEmailChange, { body: { code: this.codeForm.getRawValue().code.trim() } }));
      toast.success('Почта изменена', { description: 'Входите теперь с новым адресом.' });
      this.cancel();
    } catch (e) {
      this.error.set(problemMessage(e, 'Не удалось сменить почту.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected cancel(): void {
    this.form.reset();
    this.codeForm.reset();
    this.error.set(null);
    this.step.set('closed');
  }
}
