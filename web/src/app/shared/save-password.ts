/**
 * Предложить браузеру сохранить пароль. Вход идёт без перезагрузки страницы, и не каждый браузер сам замечает,
 * что вход удался. Chrome, Edge, Яндекс Браузер и Android умеют сохранять явно (Credential Management API);
 * Safari такого API не знает — ему хватает полей с autocomplete="username" / "current-password".
 */
export async function offerToSavePassword(email: string, password: string): Promise<void> {
  try {
    const Credential = (window as { PasswordCredential?: new (data: { id: string; password: string }) => Credential }).PasswordCredential;
    if (!Credential || !navigator.credentials?.store) return;
    await navigator.credentials.store(new Credential({ id: email, password }));
  } catch {
    // Пользователь отказался или браузер запретил — ничего страшного.
  }
}
