import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { IsActiveMatchOptions, NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideBookOpen, lucideChartColumn, lucideGamepad2, lucideLogOut, lucidePawPrint, lucidePlay, lucideShieldCheck, lucideUserRound, lucideUsers } from './core/header-icons';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmToaster } from '@spartan-ng/helm/sonner';
import { Api } from './core/api/api';
import { getMe } from './core/api/fn/profile/get-me';
import { AuthService } from './core/auth/auth.service';
import { I18n } from './core/i18n/i18n';
import { PetCompanion } from './features/pet/pet-companion';
import { PetEvent } from './features/pet/pet-event';
import { EmailBanner } from './shared/email-banner';
import { PlusStatus } from './shared/plus-status';
import { SupportStatus } from './shared/support-status';
import { AccentSetting } from './shared/accent';
import { SocialBadge } from './shared/social-badge';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, NgIcon, HlmButtonImports, HlmToaster, PetCompanion, PetEvent, EmailBanner],
  providers: [provideIcons({ lucideBookOpen, lucideChartColumn, lucideGamepad2, lucideLogOut, lucidePawPrint, lucidePlay, lucideShieldCheck, lucideUserRound, lucideUsers })],
  templateUrl: './app.html',
  host: { class: 'flex min-h-dvh flex-col' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly badge = inject(SocialBadge);
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);
  private readonly support = inject(SupportStatus);
  protected readonly plus = inject(PlusStatus);
  private readonly accent = inject(AccentSetting);
  private readonly router = inject(Router);
  /** Админке нужна ширина: таблицы, конструктор питомцев. Остальные страницы — узкой колонкой для чтения. */
  protected readonly wide = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects.startsWith('/admin')),
    ),
    { initialValue: false },
  );

  constructor() {
    // Раньше отметка «поддержал» жила в браузере и скрывала приглашения у всех, кто входил с него, — убираем её.
    try {
      localStorage.removeItem('owlish-supporter');
    } catch {
      // нет localStorage — нечего убирать
    }

    // Язык интерфейса хранится в профиле: после входа берём его оттуда (выбран на другом устройстве — применится и здесь).
    effect(() => {
      if (this.auth.isAuthenticated()) {
        this.api.invoke(getMe).then(
          (me) => {
            this.support.set(!!me.supporter);
            this.plus.setFrom(me);
            this.accent.accent.set(me.settings.accent === 'American' ? 'American' : 'British');
            void this.i18n.use(me.settings.interfaceLanguage);
          },
          () => undefined,
        );
      }
    });
  }

  /** «Админка» (/admin → /admin/users) подсвечена в любом её разделе. */
  protected readonly adminMatch: IsActiveMatchOptions = { paths: 'subset', queryParams: 'ignored', fragment: 'ignored', matrixParams: 'ignored' };

  protected logout(): void {
    void this.auth.logout();
  }
}
