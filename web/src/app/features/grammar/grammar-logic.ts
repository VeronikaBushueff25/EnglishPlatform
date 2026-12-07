import { GrammarTopicCardDto } from '../../core/api/models/grammar-topic-card-dto';
import { TopicStatus } from '../../core/api/models/topic-status';

/** Порядок разделов в списке: от основ к сложному. Незнакомые разделы — в конце, по алфавиту. */
export const SECTION_ORDER = [
  'Основы',
  'Существительные и артикли',
  'Времена',
  'Будущее время',
  'Модальные глаголы',
  'Прилагательные и наречия',
  'Глагол и его формы',
  'Предлоги',
  'Вопросы и сложные предложения',
  'Условия и косвенная речь',
  'Правописание',
];

export const OTHER_SECTION = 'Другое';

const LEVEL_ORDER = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];

export const STATUS_LABELS: Record<NonNullable<TopicStatus>, string> = {
  New: 'Новая',
  Learning: 'Учу',
  Due: 'Пора повторить',
  Mastered: 'Усвоено',
};

export const STATUS_CLASSES: Record<NonNullable<TopicStatus>, string> = {
  New: 'bg-muted text-muted-foreground',
  Learning: 'bg-sky-500/15 text-sky-700 dark:text-sky-300',
  Due: 'bg-amber-500/15 text-amber-700 dark:text-amber-300',
  Mastered: 'bg-emerald-500/15 text-emerald-700 dark:text-emerald-300',
};

export interface TopicSection {
  name: string;
  topics: GrammarTopicCardDto[];
  mastered: number;
}

/** Темы по разделам; внутри раздела — от простого уровня к сложному. */
export function groupBySection(topics: GrammarTopicCardDto[]): TopicSection[] {
  const map = new Map<string, GrammarTopicCardDto[]>();
  for (const t of topics) {
    const name = t.section?.trim() || OTHER_SECTION;
    map.set(name, [...(map.get(name) ?? []), t]);
  }
  const rank = (name: string) => {
    const i = SECTION_ORDER.indexOf(name);
    return i < 0 ? SECTION_ORDER.length : i;
  };
  const level = (l: string | null | undefined) => (l ? LEVEL_ORDER.indexOf(l) : -1);
  return [...map.entries()]
    .sort(([a], [b]) => rank(a) - rank(b) || a.localeCompare(b, 'ru'))
    .map(([name, list]) => ({
      name,
      topics: [...list].sort((a, b) => level(a.level) - level(b.level)),
      mastered: list.filter((t) => t.progress.status === 'Mastered').length,
    }));
}

/**
 * Предложение с подставленным ответом. «are … running» для двух пропусков раскладывается по ним; «—» значит
 * «ничего не нужно» — пропуск убирается.
 */
export function fillPrompt(prompt: string, answer: string): string {
  const gaps = prompt.split('___').length - 1;
  if (gaps === 0) return prompt;
  const parts = answer.split('…').map((p) => p.trim());
  const values = parts.length === gaps ? parts : [answer.trim(), ...Array(gaps - 1).fill('')];
  let i = 0;
  return prompt
    .replace(/___/g, () => {
      const v = values[i++] ?? '';
      return v === '—' ? '' : v;
    })
    .replace(/\s{2,}/g, ' ')
    .replace(/^\s+|\s+(?=[.,!?])/g, '')
    .replace(/^([a-z])/, (c) => c.toUpperCase());
}

/** Склонение «тема»: 1 тема, 2 темы, 5 тем. */
export function topicsWord(n: number): string {
  const mod10 = n % 10;
  const mod100 = n % 100;
  if (mod10 === 1 && mod100 !== 11) return 'тема';
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return 'темы';
  return 'тем';
}

export interface ExerciseValue {
  prompt: string;
  options: string[];
  explanation: string | null;
}

/** Упражнения в текст для админки: «Предложение с ___ | верный | неверный | неверный >> пояснение», по одному в строке. */
export function exercisesToText(exercises: ExerciseValue[]): string {
  return exercises.map((e) => [e.prompt, ...e.options].join(' | ') + (e.explanation ? ` >> ${e.explanation}` : '')).join('\n');
}

/** Разбор текста упражнений. В problems — номера строк с ошибками и что не так. */
export function parseExercises(text: string): { exercises: ExerciseValue[]; problems: string[] } {
  const exercises: ExerciseValue[] = [];
  const problems: string[] = [];
  text.split(/\r?\n/).forEach((raw, i) => {
    const line = raw.trim();
    if (!line) return;
    const [main, ...rest] = line.split('>>');
    const explanation = rest.join('>>').trim() || null;
    const [prompt, ...options] = main.split('|').map((p) => p.trim());
    const clean = options.filter((o) => o.length > 0);
    if (!prompt) problems.push(`Строка ${i + 1}: нет предложения`);
    else if (clean.length < 2) problems.push(`Строка ${i + 1}: нужно хотя бы два варианта через «|»`);
    else if (clean.length > 4) problems.push(`Строка ${i + 1}: не больше четырёх вариантов`);
    else if (new Set(clean.map((o) => o.toLowerCase())).size !== clean.length) problems.push(`Строка ${i + 1}: варианты повторяются`);
    else exercises.push({ prompt, options: clean, explanation });
  });
  return { exercises, problems };
}
