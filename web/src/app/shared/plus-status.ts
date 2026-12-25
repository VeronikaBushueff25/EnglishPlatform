import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Api } from '../core/api/api';
import { getPlusOffer } from '../core/api/fn/plus/get-plus-offer';
import { getMe } from '../core/api/fn/profile/get-me';
import { PlusOfferDto } from '../core/api/models/plus-offer-dto';
import { MeResponse } from '../core/api/models/me-response';
import { AuthService } from '../core/auth/auth.service';

/** Код ошибки сервера «это в Plus / бесплатный лимит закончился». */
export const PLUS_REQUIRED = 'plus.required';

/** Сервер ответил «нужен Plus» — показываем приглашение оформить подписку, а не просто ошибку. */
export function isPlusRequired(error: unknown): boolean {
  if (!(error instanceof HttpErrorResponse) || error.status !== 403) return false;
  const body = typeof error.error === 'string' ? safeParse(error.error) : error.error;
  return !!body && typeof body === 'object' && (body as { code?: unknown }).code === PLUS_REQUIRED;
}

function safeParse(raw: string): unknown {
  try {
    return JSON.parse(raw);
  } catch {
    return null;
  }
}

/**
 * Plus текущего пользователя — по профилю с сервера. Значение задаёт App после загрузки профиля; страница Plus
 * обновляет его после промокода. undefined — ещё не загружено.
 */
@Injectable({ providedIn: 'root' })
export class PlusStatus {
  private readonly auth = inject(AuthService);
  private readonly api = inject(Api);
  private readonly known = signal<{ userId: string; until: string | null } | null>(null);
  private readonly offer = signal<PlusOfferDto | null>(null);
  private offerLoading?: Promise<PlusOfferDto | null>;

  /** Plus открыт пользователям (на сервере Plus:Enabled). Пока не загружено или выключено — Plus нигде не показываем. */
  readonly enabled = computed(() => this.offer()?.enabled === true);

  /** Показывать ли особое «для Plus»: Plus открыт всем или уже есть у этого пользователя (включили в админке). */
  readonly visible = computed(() => this.enabled() || this.active() === true);

  constructor() {
    void this.loadOffer();
  }

  /** Условия Plus с сервера (один запрос на запуск). */
  loadOffer(): Promise<PlusOfferDto | null> {
    return (this.offerLoading ??= this.api.invoke(getPlusOffer).then(
      (o) => {
        this.offer.set(o);
        return o;
      },
      () => {
        this.offerLoading = undefined;
        return null;
      },
    ));
  }

  /** До какого момента действует Plus (null — нет), undefined — ещё не известно. */
  readonly until = computed(() => {
    const user = this.auth.user();
    const known = this.known();
    return user && known?.userId === user.id ? known.until : undefined;
  });

  readonly active = computed(() => {
    const until = this.until();
    return until === undefined ? undefined : until !== null && new Date(until) > new Date();
  });

  setFrom(me: MeResponse): void {
    const user = this.auth.user();
    if (user) this.known.set({ userId: user.id, until: me.plan === 'Plus' ? (me.plusUntil ?? null) : null });
  }

  /** Перечитать профиль — после промокода или если подписка могла закончиться. */
  async refresh(): Promise<void> {
    try {
      this.setFrom(await this.api.invoke(getMe));
    } catch {
      // нет связи — оставим как было
    }
  }
}

/** Страница /plus — пока Plus скрыт, только для админа (посмотреть, как она выглядит). */
export const plusGuard: CanActivateFn = async () => {
  const plus = inject(PlusStatus);
  const auth = inject(AuthService);
  const router = inject(Router);
  const offer = await plus.loadOffer();
  return offer?.enabled || auth.isAdmin() ? true : router.createUrlTree(['/']);
};
