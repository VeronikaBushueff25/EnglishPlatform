import { PetDto } from '../../core/api/models/pet-dto';
import { SUPPORT_EVERY_DAYS, SUPPORT_LINES, asksForSupport, petLine } from './pet-store';

const pet = (over: Partial<PetDto> = {}): PetDto =>
  ({ mood: 'Happy', studiedToday: true, lessonsCompleted: 5, quests: [], treats: 0, satiety: 90, streak: 0, xp: 0, nextLevelXp: 100, ...over }) as PetDto;

/** День, в который питомец может попросить (и соседний, в который нет). */
function days(): { ask: Date; quiet: Date } {
  const base = new Date(2026, 11, 1, 12);
  for (let i = 0; i < SUPPORT_EVERY_DAYS; i++) {
    const d = new Date(base.getTime() + i * 86_400_000);
    if (asksForSupport(pet(), false, d)) return { ask: d, quiet: new Date(d.getTime() + 86_400_000) };
  }
  throw new Error('нет дня с просьбой');
}

describe('pet asks for support', () => {
  it('asks only on some days, after studying, and never supporters or unknown status', () => {
    const { ask, quiet } = days();
    expect(asksForSupport(pet(), false, quiet)).toBe(false);
    expect(asksForSupport(pet(), true, ask)).toBe(false);
    expect(asksForSupport(pet(), undefined, ask)).toBe(false);
    expect(asksForSupport(pet({ studiedToday: false }), false, ask)).toBe(false);
    expect(asksForSupport(pet({ lessonsCompleted: 2 }), false, ask)).toBe(false);
    expect(asksForSupport(pet({ mood: 'Sad' }), false, ask)).toBe(false);
  });

  it('the request is one of the lines in rotation and links to the support page', () => {
    const { ask } = days();
    const said = Array.from({ length: 10 }, (_, tick) => petLine(pet(), [], tick, ask, false));
    const request = said.find((l) => SUPPORT_LINES.includes(l));
    expect(request?.link?.url).toBe('/support');
    expect(said.some((l) => !SUPPORT_LINES.includes(l))).toBe(true);
    expect(Array.from({ length: 10 }, (_, tick) => petLine(pet(), [], tick, ask, true)).some((l) => SUPPORT_LINES.includes(l))).toBe(false);
  });
});
