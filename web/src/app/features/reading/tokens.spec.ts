import { phrase, sentenceAround, tokenize } from './tokens';

describe('sentenceAround', () => {
  const tokens = tokenize("Hi there! We don't know Kate's plan. Maybe tomorrow");

  it('finds the sentence of a word in the middle of a paragraph', () => {
    const s = sentenceAround(tokens, 4); // know
    expect(phrase(tokens, s.from, s.to)).toBe("We don't know Kate's plan");
  });

  it('handles the first and the unfinished last sentence', () => {
    const first = sentenceAround(tokens, 0);
    expect(phrase(tokens, first.from, first.to)).toBe('Hi there');
    const last = sentenceAround(tokens, 7);
    expect(phrase(tokens, last.from, last.to)).toBe('Maybe tomorrow');
  });
});
