/** Та же логика, что на сервере (ErrorSentence.Locate): для предпросмотра в админке и подсветки в игре. */

export const MAX_ERROR_WORDS = 3;

export interface ErrorSpan {
  start: number;
  length: number;
  /** Исправление этих слов; пусто — слово лишнее. */
  fix: string;
}

export const tokens = (sentence: string): string[] => sentence.split(/\s+/).filter(Boolean);

export function locateError(wrong: string, correct: string): ErrorSpan | null {
  const w = tokens(wrong);
  const c = tokens(correct);
  let prefix = 0;
  while (prefix < w.length && prefix < c.length && w[prefix] === c[prefix]) prefix++;
  let suffix = 0;
  while (suffix < w.length - prefix && suffix < c.length - prefix && w[w.length - 1 - suffix] === c[c.length - 1 - suffix]) suffix++;
  const length = w.length - prefix - suffix;
  if (length < 1 || length > MAX_ERROR_WORDS) return null;
  return { start: prefix, length, fix: c.slice(prefix, c.length - suffix).join(' ') };
}

/** Почему пару нельзя сохранить; null — можно. Тексты как на сервере. */
export function errorProblem(wrong: string, correct: string): string | null {
  const w = tokens(wrong);
  const c = tokens(correct);
  if (w.length === 0 || c.length === 0) return null;
  if (w.join(' ') === c.join(' ')) return 'Предложения совпадают — ошибки нет';
  if (locateError(wrong, correct)) return null;
  const added = w.length < c.length ? locateError(correct, wrong) : null;
  return added && added.fix === ''
    ? 'В исправлении слово только добавлено — на что нажать? Пусть ошибка будет в слове, которое есть в предложении'
    : `Предложения отличаются больше чем ${MAX_ERROR_WORDS} словами подряд — сделайте одну ошибку`;
}

/** Слова исправленного предложения с отметкой, какие из них — исправление (для подсветки). */
export function correctedParts(tokensOfWrong: readonly string[], span: ErrorSpan): { text: string; fixed: boolean }[] {
  const before = tokensOfWrong.slice(0, span.start).map((text) => ({ text, fixed: false }));
  const fix = tokens(span.fix).map((text) => ({ text, fixed: true }));
  const after = tokensOfWrong.slice(span.start + span.length).map((text) => ({ text, fixed: false }));
  return [...before, ...fix, ...after];
}

/** Очки: верно без подсказки — 2, с подсказкой — 1, неверно — 0. */
export const findErrorPoints = (correct: boolean, hinted: boolean): number => (correct ? (hinted ? 1 : 2) : 0);
