import { fileNameFrom } from './export-words';

describe('export file name', () => {
  it('reads the UTF-8 name, then the plain one, then falls back', () => {
    expect(fileNameFrom("attachment; filename=owlish-words-2026-12-02.xlsx; filename*=UTF-8''owlish-words-2026-12-02.xlsx", 'x')).toBe(
      'owlish-words-2026-12-02.xlsx',
    );
    expect(fileNameFrom('attachment; filename="words.csv"', 'x')).toBe('words.csv');
    expect(fileNameFrom(null, 'owlish-words.csv')).toBe('owlish-words.csv');
  });
});
