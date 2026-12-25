import { exampleParts } from './subtitles-logic';

describe('exampleParts', () => {
  it('marks every form of the word as a whole word', () => {
    expect(exampleParts('The suspect knows two suspects.', ['suspect', 'suspects'])).toEqual([
      { text: 'The ', hit: false },
      { text: 'suspect', hit: true },
      { text: ' knows two ', hit: false },
      { text: 'suspects', hit: true },
      { text: '.', hit: false },
    ]);
  });

  it('does not mark part of a longer word and keeps the text intact', () => {
    const parts = exampleParts('He was suspected.', ['suspect']);
    expect(parts.every((p) => !p.hit)).toBe(true);
    expect(parts.map((p) => p.text).join('')).toBe('He was suspected.');
  });

  it('marks a possessive form', () => {
    expect(exampleParts("My mom's car", ['mom']).filter((p) => p.hit).map((p) => p.text)).toEqual(["mom's"]);
  });
});
