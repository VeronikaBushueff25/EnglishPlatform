import { correctedParts, errorProblem, findErrorPoints, locateError, tokens } from './find-error-logic';

describe('find the error', () => {
  it('locates the differing words like the server does', () => {
    expect(locateError("She don't like coffee.", "She doesn't like coffee.")).toEqual({ start: 1, length: 1, fix: "doesn't" });
    expect(locateError('I am agree with you.', 'I agree with you.')).toEqual({ start: 1, length: 1, fix: '' });
    expect(locateError('What time it is?', 'What time is it?')).toEqual({ start: 2, length: 2, fix: 'is it?' });
  });

  it('explains why a pair cannot be saved', () => {
    expect(errorProblem('I like tea.', 'I like tea.')).toContain('совпадают');
    expect(errorProblem('She going home.', 'She is going home.')).toContain('добавлено');
    expect(errorProblem('I like tea very much.', 'We all really enjoy coffee.')).toContain('больше чем');
    expect(errorProblem('He play tennis.', 'He plays tennis.')).toBeNull();
  });

  it('marks corrected words, and removes an extra word', () => {
    const wrong = tokens('I am agree with you.');
    expect(correctedParts(wrong, { start: 1, length: 1, fix: '' }).map((p) => p.text).join(' ')).toBe('I agree with you.');
    const parts = correctedParts(tokens('Look! It rain.'), { start: 2, length: 1, fix: 'is raining.' });
    expect(parts.filter((p) => p.fixed).map((p) => p.text)).toEqual(['is', 'raining.']);
  });

  it('a hint halves the points', () => {
    expect(findErrorPoints(true, false)).toBe(2);
    expect(findErrorPoints(true, true)).toBe(1);
    expect(findErrorPoints(false, false)).toBe(0);
  });
});
