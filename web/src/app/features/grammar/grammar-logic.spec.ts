import { describe, expect, it } from 'vitest';
import { exercisesToText, fillPrompt, groupBySection, parseExercises, topicsWord } from './grammar-logic';
import { GrammarTopicCardDto } from '../../core/api/models/grammar-topic-card-dto';

const card = (slug: string, section: string | null, level: string | null, status: 'New' | 'Mastered' = 'New'): GrammarTopicCardDto => ({
  id: slug,
  slug,
  title: slug,
  section,
  level,
  summary: '',
  exerciseCount: 8,
  progress: { slug, status, attempts: 0, lastScore: 0, bestScore: 0, strength: 0, dueAt: null },
});

describe('grammar logic', () => {
  it('fills gaps, including two-part answers and «no article»', () => {
    expect(fillPrompt('She ___ a doctor.', 'is')).toBe('She is a doctor.');
    expect(fillPrompt('Why ___ you ___?', 'are … running')).toBe('Why are you running?');
    expect(fillPrompt('We need ___ advice.', '—')).toBe('We need advice.');
    expect(fillPrompt('___ sun rises in the east.', 'The')).toBe('The sun rises in the east.');
  });

  it('groups topics by known section order and sorts by level', () => {
    const sections = groupBySection([card('b', 'Времена', 'B1'), card('a', 'Времена', 'A1', 'Mastered'), card('x', 'Основы', 'A1'), card('z', null, null)]);
    expect(sections.map((s) => s.name)).toEqual(['Основы', 'Времена', 'Другое']);
    expect(sections[1].topics.map((t) => t.slug)).toEqual(['a', 'b']);
    expect(sections[1].mastered).toBe(1);
  });

  it('round-trips exercises through the admin text format and reports bad lines', () => {
    const text = 'She ___ a nurse. | is | are | am >> she — is\n\nBad line | only';
    const { exercises, problems } = parseExercises(text);
    expect(exercises).toEqual([{ prompt: 'She ___ a nurse.', options: ['is', 'are', 'am'], explanation: 'she — is' }]);
    expect(problems).toEqual(['Строка 3: нужно хотя бы два варианта через «|»']);
    expect(exercisesToText(exercises)).toBe('She ___ a nurse. | is | are | am >> she — is');
  });

  it('declines the word «тема»', () => {
    expect([1, 2, 5, 11, 21, 22].map(topicsWord)).toEqual(['тема', 'темы', 'тем', 'тем', 'тема', 'темы']);
  });
});
