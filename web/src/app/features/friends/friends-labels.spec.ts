import { describe, expect, it } from 'vitest';
import { FeedItemDto } from '../../core/api/models/feed-item-dto';
import { NotificationDto } from '../../core/api/models/notification-dto';
import { ago, days, feedText, friendMood, notificationText } from './friends-labels';

const item = (kind: FeedItemDto['kind'], title: string, value = 0): FeedItemDto => ({
  id: '1', userId: 'u', nickname: 'anna', kind, title, value, species: null, createdAt: new Date().toISOString(), reactions: [], myReaction: null,
});
const note = (kind: NotificationDto['kind'], text: string | null = null): NotificationDto => ({
  id: '1', kind, actorId: 'a', actorNickname: 'boris', text, createdAt: new Date().toISOString(), read: false,
});

describe('friends labels', () => {
  it('describes feed events', () => {
    expect(feedText(item('PetLevel', 'Мурка', 5))).toBe('Питомец Мурка: новый уровень — 5!');
    expect(feedText(item('Streak', '', 22))).toBe('Серия: 22 дня подряд');
    expect(feedText(item('GrammarMastered', 'Past Simple'))).toBe('Тема грамматики усвоена: «Past Simple»');
  });

  it('describes notifications', () => {
    expect(notificationText(note('Treat', 'Бублик'))).toBe('boris угощает Бублик печенькой');
    expect(notificationText(note('Wave'))).toBe('boris машет вам');
    expect(notificationText(note('Reaction', '🔥'))).toBe('boris отмечает ваше достижение: огонь');
  });

  it('shows pets of friends who studied as happy', () => {
    const pet = { name: 'x', species: 'Cat', palette: 'ginger', accessory: null, mood: 'Sad', stage: 'Adult', level: 2, decor: [] };
    expect(friendMood(pet, true)).toBe('happy');
    expect(friendMood(pet, false)).toBe('sad');
    expect(friendMood({ ...pet, mood: 'Away' }, true)).toBe('away');
  });

  it('formats time and days', () => {
    const now = new Date('2026-12-08T12:00:00Z');
    expect(ago('2026-12-08T11:55:00Z', now)).toBe('5 мин назад');
    expect(ago('2026-12-07T10:00:00Z', now)).toBe('вчера');
    expect([1, 3, 5, 21].map(days)).toEqual(['день', 'дня', 'дней', 'день']);
  });
});
