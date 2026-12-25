import { ChangeDetectionStrategy, Component, Injectable, inject, input, signal } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideVolume2 } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';

/** Язык голоса: на части Android-устройств он приходит как en_US, а не en-US. */
const langOf = (voice: SpeechSynthesisVoice): string => voice.lang.replace('_', '-').toLowerCase();

import { Accent, AccentSetting } from './accent';

export type { Accent } from './accent';

/** Английский голос выбранного акцента, иначе другого, иначе любой английский; null — английских голосов нет. */
export function pickVoice(voices: readonly SpeechSynthesisVoice[], accent: Accent = 'British'): SpeechSynthesisVoice | null {
  const [first, second] = accent === 'American' ? ['en-us', 'en-gb'] : ['en-gb', 'en-us'];
  return (
    voices.find((v) => langOf(v) === first) ??
    voices.find((v) => langOf(v) === second) ??
    voices.find((v) => langOf(v).startsWith('en')) ??
    null
  );
}

/** Адрес озвучки на сервере (Piper): одинаковый звук на любом устройстве, кешируется и браузером, и сервером. */
export function speechUrl(text: string, accent: Accent, rootUrl = ''): string {
  return `${rootUrl}/api/v1/speech?text=${encodeURIComponent(text.trim())}&accent=${accent === 'American' ? 'american' : 'british'}`;
}

/** Сервер озвучивает до 200 символов — длиннее (целый текст) читает голос устройства. */
export const SERVER_SPEECH_MAX = 200;

/** Сможет ли браузер сыграть файл: Safari, например, не играет .ogg из Викисловаря. */
function canPlay(url: string): boolean {
  const ext = url.split('?')[0].split('.').pop()?.toLowerCase();
  const type = ext === 'ogg' || ext === 'oga' ? 'audio/ogg' : ext === 'mp3' ? 'audio/mpeg' : ext === 'wav' ? 'audio/wav' : null;
  return type === null || new Audio().canPlayType(type) !== '';
}

type Problem = 'noSpeech' | 'noEnglish' | 'failed';

const HINTS: Record<Problem, { title: string; description: string }> = {
  noSpeech: {
    title: 'Этот браузер не умеет произносить слова',
    description: 'Откройте Owlish в Chrome, Safari, Edge или Яндекс Браузере — во встроенных браузерах Telegram и VK звука нет.',
  },
  noEnglish: {
    title: 'На устройстве нет английского голоса',
    description:
      'Android: Настройки → Система → Язык и ввод → Синтез речи → Google → установить English. iPhone: Настройки → Универсальный доступ → Устный контент → Голоса → English.',
  },
  failed: {
    title: 'Не получилось воспроизвести звук',
    description: 'Проверьте громкость и беззвучный режим (на iPhone — переключатель сбоку), затем нажмите ещё раз.',
  },
};

/**
 * Произношение. Сначала — озвучка на сервере выбранным акцентом (обычный аудиофайл: играет в любом браузере, даже во
 * встроенных браузерах мессенджеров). Если сервер не ответил — запись из общей базы, если она есть, затем синтезатор
 * речи устройства (голос того же акцента, если установлен). Дважды подряд не вышло с сервера — до перезагрузки
 * страницы сразу берём голос устройства, чтобы не ждать.
 */
@Injectable({ providedIn: 'root' })
export class Pronunciation {
  readonly supported = typeof window !== 'undefined' && 'speechSynthesis' in window;
  /** Британское или американское — из профиля. */
  readonly accent = inject(AccentSetting).accent;
  private voices: SpeechSynthesisVoice[] = [];
  private readonly hinted = new Set<Problem>();
  private serverFailures = 0;
  private current: HTMLAudioElement | null = null;

  constructor() {
    if (!this.supported) return;
    // Список голосов в Chrome и на Android приходит не сразу: при первом обращении он пуст.
    const load = () => (this.voices = window.speechSynthesis.getVoices());
    load();
    window.speechSynthesis.addEventListener?.('voiceschanged', load);
  }

  /** <paramref name="rate"/> — скорость: 1 — обычная, 0.6 — медленно (для фраз в читалке). */
  speak(text: string, audioUrl?: string | null, rate = 1): void {
    const clean = text.trim();
    if (!clean) return;
    if (this.serverFailures < 2 && clean.length <= SERVER_SPEECH_MAX && typeof Audio !== 'undefined') {
      // Audio создаётся прямо в обработчике нажатия: так iPhone разрешает воспроизведение.
      this.play(speechUrl(clean, this.accent()), () => {
        this.serverFailures++;
        this.fallback(clean, audioUrl, rate);
      }, () => (this.serverFailures = 0), rate);
      return;
    }
    this.fallback(clean, audioUrl, rate);
  }

  private fallback(text: string, audioUrl: string | null | undefined, rate: number): void {
    if (audioUrl && canPlay(audioUrl)) {
      this.play(audioUrl, () => this.synthesize(text, rate), undefined, rate);
      return;
    }
    this.synthesize(text, rate);
  }

  /** Проигрывает файл; новый звук останавливает предыдущий. */
  private play(url: string, onFail: () => void, onOk?: () => void, rate = 1): void {
    this.current?.pause();
    const audio = new Audio(url);
    audio.playbackRate = rate;
    this.current = audio;
    let failed = false;
    const fail = () => {
      if (failed) return;
      failed = true;
      onFail();
    };
    audio.addEventListener('error', fail, { once: true });
    audio.play().then(() => onOk?.(), fail);
  }

  private synthesize(text: string, rate = 1): void {
    if (!this.supported) {
      this.hint('noSpeech');
      return;
    }
    const synth = window.speechSynthesis;
    if (this.voices.length === 0) this.voices = synth.getVoices();
    const voice = pickVoice(this.voices, this.accent());
    // Голоса есть, но ни одного английского — слово прочитается русским голосом или не прочитается вовсе.
    if (this.voices.length > 0 && !voice) this.hint('noEnglish');

    // cancel() прямо перед speak() в Chrome иногда «глотает» новую фразу — отменяем, только если что-то звучит.
    if (synth.speaking || synth.pending) synth.cancel();
    // Chrome на Android иногда оставляет синтезатор на паузе после сворачивания вкладки.
    synth.resume();

    const utterance = new SpeechSynthesisUtterance(text);
    utterance.lang = voice?.lang.replace('_', '-') ?? (this.accent() === 'American' ? 'en-US' : 'en-GB');
    utterance.rate = 0.9 * rate;
    if (voice) utterance.voice = voice;
    utterance.onerror = (e) => {
      if (e.error === 'interrupted' || e.error === 'canceled') return;
      this.hint(e.error === 'language-unavailable' || e.error === 'voice-unavailable' ? 'noEnglish' : 'failed');
    };
    synth.speak(utterance);
  }

  private hint(problem: Problem): void {
    if (this.hinted.has(problem)) return;
    this.hinted.add(problem);
    toast.info(HINTS[problem].title, { description: HINTS[problem].description, duration: 10_000 });
  }
}

/**
 * Кнопка «послушать». Клик не всплывает: кнопку ставят внутрь кликабельных карточек. Показывается всегда:
 * если браузер не умеет говорить, по нажатию объясним, что сделать, — иначе человек просто не узнает о звуке.
 */
@Component({
  selector: 'app-speak-button',
  imports: [NgIcon, HlmButtonImports],
  providers: [provideIcons({ lucideVolume2 })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      hlmBtn
      variant="ghost"
      size="icon"
      type="button"
      class="text-muted-foreground hover:text-primary shrink-0"
      [class.text-primary]="playing()"
      [attr.aria-label]="'Послушать: ' + text()"
      (click)="play($event)"
    >
      <ng-icon name="lucideVolume2" class="text-lg" />
    </button>
  `,
})
export class SpeakButton {
  protected readonly pronunciation = inject(Pronunciation);
  readonly text = input.required<string>();
  readonly audioUrl = input<string | null | undefined>(null);
  protected readonly playing = signal(false);

  protected play(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.pronunciation.speak(this.text(), this.audioUrl());
    this.playing.set(true);
    setTimeout(() => this.playing.set(false), 800);
  }
}
