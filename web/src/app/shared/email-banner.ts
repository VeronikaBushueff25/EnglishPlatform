import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideMail, lucideX } from '@ng-icons/lucide';
import { filter, map } from 'rxjs';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { AuthService } from '../core/auth/auth.service';

const HIDDEN_KEY = 'owlish-email-banner-hidden';

/** Напоминание «Подтвердите почту» под шапкой. Скрыть можно до конца сеанса; на самой странице кода не показываем. */
@Component({
  selector: 'app-email-banner',
  imports: [RouterLink, NgIcon, HlmButtonImports],
  providers: [provideIcons({ lucideMail, lucideX })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (visible()) {
      <div class="border-b border-amber-200 bg-amber-50 text-amber-950 dark:border-amber-400/30 dark:bg-amber-400/10 dark:text-amber-100">
        <div class="mx-auto flex w-full max-w-5xl items-center gap-3 px-4 py-2 text-sm">
          <ng-icon name="lucideMail" class="shrink-0" />
          <p class="min-w-0 flex-1">Подтвердите почту — без этого не получится восстановить пароль.</p>
          <a hlmBtn size="sm" variant="outline" routerLink="/confirm-email" class="shrink-0">Ввести код</a>
          <button hlmBtn size="icon" variant="ghost" type="button" class="size-8 shrink-0" aria-label="Скрыть" (click)="hide()">
            <ng-icon name="lucideX" />
          </button>
        </div>
      </div>
    }
  `,
})
export class EmailBanner {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly hidden = signal(readHidden());
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  protected readonly visible = computed(
    () => this.auth.isAuthenticated() && !this.auth.emailConfirmed() && !this.hidden() && !this.url().startsWith('/confirm-email'),
  );

  protected hide(): void {
    this.hidden.set(true);
    try {
      sessionStorage.setItem(HIDDEN_KEY, '1');
    } catch {
      // без sessionStorage просто скроем до перезагрузки
    }
  }
}

function readHidden(): boolean {
  try {
    return sessionStorage.getItem(HIDDEN_KEY) === '1';
  } catch {
    return false;
  }
}
