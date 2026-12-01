import { LEVEL_WORDS, forecast } from './level-forecast';

const days = (perDay: number, count = 30) => Array.from({ length: count }, () => ({ newWords: perDay }));
const today = new Date(2026, 11, 1);

describe('level forecast', () => {
  it('counts the way from the tested level to the next one', () => {
    const f = forecast('B1', 500, days(5), 10, today);
    expect(f.current).toBe('B1');
    expect(f.next).toBe('B2');
    expect(f.known).toBe(LEVEL_WORDS.B1 + 500);
    expect(f.remaining).toBe(LEVEL_WORDS.B2 - LEVEL_WORDS.B1 - 500);
    expect(f.progress).toBeCloseTo(500 / (LEVEL_WORDS.B2 - LEVEL_WORDS.B1));
    expect(f.pace).toBe(5);
    // 1500 слов по 5 в день — 300 дней.
    expect(f.eta).toEqual(new Date(2027, 8, 27));
  });

  it('offers a faster pace with an earlier date', () => {
    const f = forecast('A2', 0, days(2), 15, today);
    expect(f.faster!.pace).toBe(15);
    expect(f.faster!.eta < f.eta!).toBe(true);
  });

  it('moves up a level when learned words pass the threshold', () => {
    const f = forecast('A1', 600, days(3), 10, today);
    expect(f.current).toBe('A2');
    expect(f.next).toBe('B1');
  });

  it('starts before A1 without a test and has no date without new words', () => {
    const f = forecast(null, 0, days(0), 10, today);
    expect(f.current).toBeNull();
    expect(f.next).toBe('A1');
    expect(f.pace).toBe(0);
    expect(f.eta).toBeNull();
    expect(f.faster).not.toBeNull();
  });

  it('pace uses only the last two weeks', () => {
    const old = days(20, 16);
    const recent = days(1, 14);
    expect(forecast('B1', 0, [...old, ...recent], 10, today).pace).toBe(1);
  });

  it('C2 is the top', () => {
    const f = forecast('C2', 100, days(5), 10, today);
    expect(f.next).toBeNull();
    expect(f.progress).toBe(1);
  });
});
