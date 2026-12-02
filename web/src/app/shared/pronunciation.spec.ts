import { pickVoice } from './pronunciation';

const voice = (lang: string, name = lang) => ({ lang, name }) as SpeechSynthesisVoice;

describe('pronunciation voice', () => {
  it('prefers British, then American, then any English', () => {
    expect(pickVoice([voice('ru-RU'), voice('en-US'), voice('en-GB')])?.lang).toBe('en-GB');
    expect(pickVoice([voice('ru-RU'), voice('en-US')])?.lang).toBe('en-US');
    expect(pickVoice([voice('en-AU')])?.lang).toBe('en-AU');
  });

  it('understands Android-style language codes', () => {
    expect(pickVoice([voice('ru_RU'), voice('en_US')])?.lang).toBe('en_US');
  });

  it('returns null when the device has no English voice', () => {
    expect(pickVoice([voice('ru-RU'), voice('de-DE')])).toBeNull();
    expect(pickVoice([])).toBeNull();
  });
});
