import { DestroyRef, signal } from '@angular/core';

/** Сколько ждать перед повторным письмом (как на сервере). */
export const RESEND_SECONDS = 60;

/** Только цифры, не больше шести: код часто вставляют вместе с пробелами. */
export const onlyCode = (value: string): string => value.replace(/\D/g, '').slice(0, 6);

/** Таймер «отправить ещё раз через N с». */
export function resendTimer(destroyRef: DestroyRef, initial = RESEND_SECONDS) {
  const left = signal(initial);
  const timer = setInterval(() => left.update((s) => Math.max(0, s - 1)), 1000);
  destroyRef.onDestroy(() => clearInterval(timer));
  return { left, restart: () => left.set(RESEND_SECONDS) };
}
