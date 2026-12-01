import { Injectable, computed, inject, signal } from '@angular/core';
import { AuthService } from '../core/auth/auth.service';

/**
 * Поддержал ли проект текущий пользователь — по данным сервера (профиль), а не браузера: на одном компьютере
 * могут входить разные люди. Значение задаёт App после загрузки профиля и страница «Поддержать» после отметки.
 */
@Injectable({ providedIn: 'root' })
export class SupportStatus {
  private readonly auth = inject(AuthService);
  private readonly known = signal<{ userId: string; supporter: boolean } | null>(null);

  /** true/false — известно для текущего пользователя; undefined — ещё не загружено. */
  readonly supporter = computed(() => {
    const user = this.auth.user();
    const known = this.known();
    return user && known?.userId === user.id ? known.supporter : undefined;
  });

  set(supporter: boolean): void {
    const user = this.auth.user();
    if (user) this.known.set({ userId: user.id, supporter });
  }
}

/** Ключ localStorage, свой для каждого пользователя (счётчики приглашений, «скрыть на месяц»). */
export function userKey(key: string, userId: string | undefined): string {
  return userId ? `${key}:${userId}` : key;
}
