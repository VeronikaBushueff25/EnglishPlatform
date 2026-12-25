import { isFormOf } from './phrase-panel';

describe('isFormOf', () => {
  it('accepts the word itself and regular forms', () => {
    expect(isFormOf('stay', 'stay')).toBe(true);
    expect(isFormOf('stayed', 'stay')).toBe(true);
    expect(isFormOf('studies', 'study')).toBe(true);
    expect(isFormOf('making', 'make')).toBe(true);
    expect(isFormOf('stopped', 'stop')).toBe(true);
    expect(isFormOf('cats', 'cat')).toBe(true);
  });

  it('rejects other words that only look similar', () => {
    expect(isFormOf('the', 'thee')).toBe(false);
    expect(isFormOf('went', 'go')).toBe(false);
    expect(isFormOf('cattle', 'cat')).toBe(false);
  });
});
