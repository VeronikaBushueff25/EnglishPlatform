import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCircleCheck, lucideMailCheck } from '@ng-icons/lucide';
import { HlmAlertImports } from '@spartan-ng/helm/alert';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { forgotPassword } from '../../../core/api/fn/auth/forgot-password';
import { resetPassword } from '../../../core/api/fn/auth/reset-password';
import { problemMessage } from '../../../core/http/problem';
import { ErrorAlert } from '../../../shared/error-alert';
import { onlyCode, resendTimer } from '../email-code';
import { PASSWORD_HINT, passwordValidators, passwordsMatch } from '../password-rules';

/**
 * Восстановление пароля в два шага: email → код из письма и новый пароль. Сервер одинаково отвечает для известных
 * и неизвестных адресов, поэтому и текст не раскрывает, есть ли такой аккаунт.
 */
@Component({
  selector: 'app-forgot-password',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgIcon,
    ErrorAlert,
    HlmAlertImports,
    HlmButtonImports,
    HlmCardImports,
    HlmFieldImports,
    HlmInputImports,
    HlmSpinnerImports,
  ],
  providers: [provideIcons({ lucideCircleCheck, lucideMailCheck })],
  templateUrl: './forgot-password.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForgotPassword {
  private readonly api = inject(Api);
  private readonly fb = inject(NonNullableFormBuilder);

  /** ?email= — со страницы входа или из старой ссылки. */
  readonly email = input<string>();

  protected readonly step = signal<'email' | 'code' | 'done'>('email');
  protected readonly passwordHint = PASSWORD_HINT;
  protected readonly emailForm = this.fb.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
  });
  protected readonly resetForm = this.fb.group(
    {
      code: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
      password: ['', passwordValidators],
      confirm: ['', Validators.required],
    },
    { validators: passwordsMatch },
  );
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly timer = resendTimer(inject(DestroyRef), 0);

  ngOnInit(): void {
    const email = this.email();
    if (email) this.emailForm.controls.email.setValue(email);
  }

  protected codeInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const value = onlyCode(input.value);
    input.value = value;
    this.resetForm.controls.code.setValue(value);
  }

  protected async sendCode(): Promise<void> {
    if (this.emailForm.invalid) {
      this.emailForm.markAllAsTouched();
      return;
    }
    await this.run(async () => {
      await this.api.invoke(forgotPassword, { body: { email: this.address() } });
      this.timer.restart();
      this.step.set('code');
    });
  }

  protected async reset(): Promise<void> {
    if (this.resetForm.invalid) {
      this.resetForm.markAllAsTouched();
      return;
    }
    const { code, password } = this.resetForm.getRawValue();
    await this.run(async () => {
      await this.api.invoke(resetPassword, { body: { email: this.address(), code, newPassword: password } });
      this.step.set('done');
    });
  }

  protected back(): void {
    this.error.set(null);
    this.step.set('email');
  }

  protected address(): string {
    return this.emailForm.getRawValue().email.trim();
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.submitting.set(true);
    this.error.set(null);
    try {
      await action();
    } catch (e) {
      this.error.set(problemMessage(e));
    } finally {
      this.submitting.set(false);
    }
  }
}
