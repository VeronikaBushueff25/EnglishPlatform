import { FeedItemDto } from '../../core/api/models/feed-item-dto';
import { FriendPetDto } from '../../core/api/models/friend-pet-dto';
import { NotificationDto } from '../../core/api/models/notification-dto';
import { PetMood, PetStage } from '../pet/pet-art';

/** Реакции: на сервере хранятся эмодзи, на экране — иконки. */
export const REACTIONS: { emoji: string; icon: string; label: string; color: string }[] = [
  { emoji: '👏', icon: 'lucideThumbsUp', label: 'Класс', color: 'text-sky-600 dark:text-sky-400' },
  { emoji: '🔥', icon: 'lucideFlame', label: 'Огонь', color: 'text-orange-500 dark:text-orange-400' },
  { emoji: '🦉', icon: 'lucideBird', label: 'Сова одобряет', color: 'text-violet-600 dark:text-violet-400' },
  { emoji: '❤️', icon: 'lucideHeart', label: 'Нравится', color: 'text-rose-500 dark:text-rose-400' },
];

export const reactionOf = (emoji: string | null | undefined) => REACTIONS.find((r) => r.emoji === emoji);

export interface IconStyle {
  icon: string;
  /** Пастельный кружок под иконкой. */
  tone: string;
}

const tone = (color: string) =>
  ({
    amber: 'bg-amber-100 text-amber-700 dark:bg-amber-400/15 dark:text-amber-300',
    orange: 'bg-orange-100 text-orange-600 dark:bg-orange-400/15 dark:text-orange-300',
    sky: 'bg-sky-100 text-sky-700 dark:bg-sky-400/15 dark:text-sky-300',
    violet: 'bg-violet-100 text-violet-700 dark:bg-violet-400/15 dark:text-violet-300',
    emerald: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-400/15 dark:text-emerald-300',
    rose: 'bg-rose-100 text-rose-600 dark:bg-rose-400/15 dark:text-rose-300',
  })[color]!;

export const FEED_STYLE: Record<string, IconStyle> = {
  PetLevel: { icon: 'lucideStar', tone: tone('amber') },
  Streak: { icon: 'lucideFlame', tone: tone('orange') },
  Words: { icon: 'lucideBookOpen', tone: tone('sky') },
  GrammarMastered: { icon: 'lucideGraduationCap', tone: tone('violet') },
  NewFriend: { icon: 'lucideHandshake', tone: tone('emerald') },
  Joined: { icon: 'lucidePartyPopper', tone: tone('rose') },
};

export const NOTIFICATION_STYLE: Record<string, IconStyle> = {
  FriendRequest: { icon: 'lucideUserPlus', tone: tone('sky') },
  FriendAccepted: { icon: 'lucideUserCheck', tone: tone('emerald') },
  Wave: { icon: 'lucideHand', tone: tone('amber') },
  Treat: { icon: 'lucideCookie', tone: tone('orange') },
  Nudge: { icon: 'lucideBellRing', tone: tone('violet') },
  InviteJoined: { icon: 'lucideMedal', tone: tone('amber') },
  Reaction: { icon: 'lucideHeart', tone: tone('rose') },
};

export const FALLBACK_STYLE: IconStyle = { icon: 'lucideSparkles', tone: tone('violet') };

/** Все иконки раздела — для provideIcons. */
export {
  lucideBellRing,
  lucideBird,
  lucideBookOpen,
  lucideCookie,
  lucideEgg,
  lucideFlame,
  lucideGraduationCap,
  lucideHand,
  lucideHandshake,
  lucideHeart,
  lucideMedal,
  lucideMoon,
  lucidePartyPopper,
  lucidePawPrint,
  lucideSparkles,
  lucideStar,
  lucideThumbsUp,
  lucideUserCheck,
  lucideUserPlus,
} from '@ng-icons/lucide';

/** Текст события ленты (без глаголов с родом — ник может быть чей угодно). */
export function feedText(item: FeedItemDto): string {
  const n = Number(item.value);
  switch (item.kind) {
    case 'PetLevel':
      return `Питомец ${item.title}: новый уровень — ${n}!`;
    case 'Streak':
      return `Серия: ${n} ${days(n)} подряд`;
    case 'Words':
      return `В словаре уже ${n} слов`;
    case 'GrammarMastered':
      return `Тема грамматики усвоена: «${item.title}»`;
    case 'NewFriend':
      return `Новый друг: ${item.title}`;
    case 'Joined':
      return `Теперь в Owlish — по приглашению ${item.title}`;
    default:
      return item.title;
  }
}


/** Текст уведомления: «ник — что сделал». */
export function notificationText(n: NotificationDto): string {
  const who = n.actorNickname;
  switch (n.kind) {
    case 'FriendRequest':
      return `${who} зовёт вас в друзья`;
    case 'FriendAccepted':
      return `${who} теперь ваш друг — заявка принята`;
    case 'Wave':
      return n.text ? `${who} и ${n.text} машут вам лапкой` : `${who} машет вам`;
    case 'Treat':
      return `${who} угощает ${n.text ?? 'вашего питомца'} печенькой`;
    case 'Nudge':
      return `${who} напоминает о занятии: ${n.text ?? 'питомец'} скучает`;
    case 'InviteJoined':
      return `${who} теперь в Owlish по вашей ссылке — у питомцев медальоны дружбы`;
    case 'Reaction':
      return `${who} отмечает ваше достижение: ${reactionOf(n.text)?.label.toLowerCase() ?? 'класс'}`;
    default:
      return who;
  }
}

/** Как питомец друга выглядит во дворе и в гостях. */
export function friendMood(pet: FriendPetDto, studiedToday: boolean): PetMood {
  if (pet.mood === 'Away') return 'away';
  if (studiedToday) return 'happy';
  return pet.mood === 'Sad' || pet.mood === 'Lonely' || pet.mood === 'Hungry' ? 'sad' : 'idle';
}

export const friendStage = (pet: FriendPetDto): PetStage => (pet.stage.toLowerCase() as PetStage) || 'adult';

export function days(n: number): string {
  const mod10 = n % 10;
  const mod100 = n % 100;
  if (mod10 === 1 && mod100 !== 11) return 'день';
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return 'дня';
  return 'дней';
}

/** «5 минут назад», «вчера», «3 дек». */
export function ago(iso: string, now = new Date()): string {
  const t = new Date(iso);
  const min = Math.round((now.getTime() - t.getTime()) / 60_000);
  if (min < 1) return 'только что';
  if (min < 60) return `${min} мин назад`;
  const h = Math.round(min / 60);
  if (h < 24) return `${h} ч назад`;
  if (h < 48) return 'вчера';
  return t.toLocaleDateString('ru-RU', { day: 'numeric', month: 'short' });
}

/** Ссылка-приглашение по нику. */
export const inviteUrl = (nickname: string): string => `${location.origin}/u/${encodeURIComponent(nickname)}`;

