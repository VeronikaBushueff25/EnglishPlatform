/** Кусок реплики-примера: выделять ли его (это изучаемое слово в одной из встретившихся форм). */
export interface ExamplePart {
  text: string;
  hit: boolean;
}

/** Делит реплику на куски и отмечает формы слова целиком (suspect, suspects — но не «suspected» внутри другого слова). */
export function exampleParts(example: string, forms: readonly string[]): ExamplePart[] {
  const wanted = new Set(forms.map((f) => f.toLowerCase()));
  const parts: ExamplePart[] = [];
  let last = 0;
  for (const match of example.matchAll(/[A-Za-z]+(?:['’][A-Za-z]+)*/g)) {
    const word = match[0];
    const lower = word.toLowerCase().replace(/’/g, "'");
    const hit = wanted.has(lower) || (lower.endsWith("'s") && wanted.has(lower.slice(0, -2)));
    if (!hit) continue;
    const start = match.index ?? 0;
    if (start > last) parts.push({ text: example.slice(last, start), hit: false });
    parts.push({ text: word, hit: true });
    last = start + word.length;
  }
  if (last < example.length) parts.push({ text: example.slice(last), hit: false });
  return parts;
}
