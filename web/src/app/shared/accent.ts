import { Injectable, signal } from '@angular/core';

export type Accent = 'British' | 'American';

/**
 * Выбранное произношение (из профиля). Отдельно от сервиса произношения: App задаёт его сразу после входа,
 * а сам сервис с иконками и подсказками грузится только на страницах, где есть звук.
 */
@Injectable({ providedIn: 'root' })
export class AccentSetting {
  readonly accent = signal<Accent>('British');
}
