import { DestroyRef, Injectable, effect, inject, signal } from '@angular/core';
import { Api } from '../core/api/api';
import { getSocialBadge } from '../core/api/fn/social/get-social-badge';
import { AuthService } from '../core/auth/auth.service';

const POLL_MS = 90_000;

/**
 * Число на значке «Друзья» в меню: непрочитанные уведомления и входящие заявки. Обновляется раз в полторы минуты
 * и при возвращении на вкладку; страница друзей вызывает refresh() сама, когда что-то прочитано.
 */
@Injectable({ providedIn: 'root' })
export class SocialBadge {
  private readonly api = inject(Api);
  private readonly auth = inject(AuthService);
  readonly count = signal(0);
  private timer: ReturnType<typeof setInterval> | undefined;

  constructor() {
    const onFocus = () => {
      if (document.visibilityState === 'visible') void this.refresh();
    };
    effect(() => {
      clearInterval(this.timer);
      if (!this.auth.isAuthenticated()) {
        this.count.set(0);
        return;
      }
      void this.refresh();
      this.timer = setInterval(() => void this.refresh(), POLL_MS);
    });
    if (typeof document !== 'undefined') document.addEventListener('visibilitychange', onFocus);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(this.timer);
      document.removeEventListener('visibilitychange', onFocus);
    });
  }

  async refresh(): Promise<void> {
    if (!this.auth.isAuthenticated() || document.visibilityState === 'hidden') return;
    try {
      const badge = await this.api.invoke(getSocialBadge);
      this.count.set(Number(badge.unread) + Number(badge.incoming));
    } catch {
      // сеть пропала — значок просто не обновится
    }
  }
}
