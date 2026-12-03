import { ChangeDetectionStrategy, Component, Injectable, booleanAttribute, input, inject, signal } from '@angular/core';
import { HlmButtonImports } from '@spartan-ng/helm/button';

/** Событие браузера «можно установить» (Chrome, Edge, Яндекс Браузер, Samsung Internet). */
interface InstallPromptEvent extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

type Platform = 'prompt' | 'ios' | 'other' | 'installed';

const HIDE_KEY = 'owlish-install-hidden';

/**
 * Установка Owlish на телефон (PWA). Событие beforeinstallprompt ловим в main.ts — оно приходит рано, до запуска
 * приложения, — и кладём в window.epInstall. На iPhone такого события нет: там только «Поделиться → На экран „Домой“».
 */
@Injectable({ providedIn: 'root' })
export class InstallApp {
  readonly platform = signal<Platform>(this.detect());

  constructor() {
    if (typeof window === 'undefined') return;
    window.addEventListener('ep-installable', () => this.platform.set(this.detect()));
    window.addEventListener('appinstalled', () => this.platform.set('installed'));
  }

  async install(): Promise<void> {
    const event = (window as { epInstall?: InstallPromptEvent }).epInstall;
    if (!event) return;
    await event.prompt();
    const { outcome } = await event.userChoice;
    (window as { epInstall?: InstallPromptEvent }).epInstall = undefined;
    this.platform.set(outcome === 'accepted' ? 'installed' : this.detect());
  }

  private detect(): Platform {
    if (typeof window === 'undefined') return 'other';
    const standalone = window.matchMedia?.('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true;
    if (standalone) return 'installed';
    if ((window as { epInstall?: unknown }).epInstall) return 'prompt';
    const ua = navigator.userAgent;
    const ios = /iPhone|iPad|iPod/.test(ua) || (ua.includes('Macintosh') && navigator.maxTouchPoints > 1);
    return ios ? 'ios' : 'other';
  }
}

/** Карточка «Поставьте Owlish на телефон». compact — на главной, с кнопкой «Скрыть»; без него — в профиле. */
@Component({
  selector: 'app-install-app',
  imports: [HlmButtonImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let p = installer.platform();
    @if (p !== 'installed' && !(compact() && (hidden() || p === 'other'))) {
      <section class="bg-card flex flex-col gap-2 rounded-3xl border p-4">
        <div class="flex items-start gap-3">
          <img src="icons/icon-192.png" alt="" class="size-11 shrink-0 rounded-xl" />
          <div class="min-w-0 flex-1">
            <h2 class="font-semibold">Owlish на главном экране</h2>
            <p class="text-muted-foreground text-sm">Открывается одним нажатием, как обычное приложение, — без адресной строки и поиска вкладки.</p>
          </div>
        </div>
        @if (p === 'prompt') {
          <div class="flex flex-wrap gap-2">
            <button hlmBtn type="button" class="h-10" (click)="installer.install()">Установить</button>
            @if (compact()) { <button hlmBtn variant="ghost" type="button" class="h-10" (click)="hide()">Не сейчас</button> }
          </div>
        } @else if (p === 'ios') {
          <ol class="text-sm list-decimal ps-5">
            <li>Откройте сайт в Safari.</li>
            <li>Нажмите «Поделиться» (квадрат со стрелкой вверх) внизу экрана.</li>
            <li>Выберите «На экран „Домой“» и нажмите «Добавить».</li>
          </ol>
          @if (compact()) { <button hlmBtn variant="ghost" size="sm" type="button" class="self-start" (click)="hide()">Понятно, скрыть</button> }
        } @else {
          <p class="text-sm">
            Откройте owlish.ru на телефоне в Chrome или Яндекс Браузере и нажмите «Установить» здесь же
            или в меню браузера (⋮) → «Добавить на главный экран». На iPhone — в Safari: «Поделиться» → «На экран „Домой“».
          </p>
        }
      </section>
    }
  `,
})
export class InstallAppCard {
  protected readonly installer = inject(InstallApp);
  readonly compact = input(false, { transform: booleanAttribute });
  protected readonly hidden = signal(readHidden());

  protected hide(): void {
    this.hidden.set(true);
    try {
      localStorage.setItem(HIDE_KEY, '1');
    } catch {
      /* приватный режим — скроем до перезагрузки */
    }
  }
}

function readHidden(): boolean {
  try {
    return localStorage.getItem(HIDE_KEY) === '1';
  } catch {
    return false;
  }
}
