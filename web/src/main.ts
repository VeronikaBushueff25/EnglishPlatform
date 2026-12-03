import { isDevMode } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';

// «Можно установить на главный экран»: событие приходит рано, поэтому ловим его до запуска приложения
// и показываем свою кнопку «Установить» (см. shared/install-app.ts).
window.addEventListener('beforeinstallprompt', (event) => {
  event.preventDefault();
  (window as { epInstall?: Event }).epInstall = event;
  window.dispatchEvent(new Event('ep-installable'));
});

bootstrapApplication(App, appConfig)
  .catch((err) => console.error(err));

// Установка на телефон и работа без сети (PWA). В режиме разработки не регистрируем, чтобы кеш не мешал.
if (!isDevMode() && 'serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch((err) => console.warn('Service worker не зарегистрирован', err));
  });
}
