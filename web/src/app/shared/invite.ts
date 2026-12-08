import { toast } from '@spartan-ng/brain/sonner';
import { Api } from '../core/api/api';
import { acceptInvite } from '../core/api/fn/social/accept-invite';

/** Ник пригласившего: запоминаем на странице /u/:nickname, пока человек регистрируется. */
export const INVITE_KEY = 'owlish-invite';

export function rememberInvite(nickname: string): void {
  try {
    localStorage.setItem(INVITE_KEY, nickname);
  } catch {
    // приватный режим — приглашение можно будет принять со страницы по ссылке
  }
}

/** Сразу после регистрации: если пришли по ссылке друга — становимся друзьями, питомцам медальоны. */
export async function acceptRememberedInvite(api: Api): Promise<void> {
  let nickname: string | null = null;
  try {
    nickname = localStorage.getItem(INVITE_KEY);
    localStorage.removeItem(INVITE_KEY);
  } catch {
    return;
  }
  if (!nickname) return;
  try {
    const result = await api.invoke(acceptInvite, { body: { nickname } });
    toast.success(result.message);
  } catch {
    // пригласивший сменил ник или приглашение уже не действует — не мешаем регистрации
  }
}
