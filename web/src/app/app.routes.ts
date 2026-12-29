import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/auth/auth.guards';
import { plusGuard } from './shared/plus-status';

/**
 * Каждая область экранов (вход, тест уровня, словарь, занятие, статистика, админка)
 * живёт в своей папке features/* и грузится лениво. Области добавляются по этапам плана.
 */
export const routes: Routes = [
  {
    path: '',
    title: 'Owlish',
    loadComponent: () => import('./features/home/home').then((m) => m.Home),
  },
  {
    path: 'login',
    title: 'Вход',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login/login').then((m) => m.Login),
  },
  {
    path: 'register',
    title: 'Регистрация',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register/register').then((m) => m.Register),
  },
  {
    path: 'forgot-password',
    title: 'Восстановление пароля',
    loadComponent: () => import('./features/auth/forgot-password/forgot-password').then((m) => m.ForgotPassword),
  },
  {
    // Старые письма со ссылкой: теперь пароль меняется по коду — ведём на восстановление.
    path: 'reset-password',
    redirectTo: 'forgot-password',
  },
  {
    path: 'confirm-email',
    title: 'Подтверждение почты',
    canActivate: [authGuard],
    loadComponent: () => import('./features/auth/confirm-email/confirm-email').then((m) => m.ConfirmEmail),
  },
  {
    path: 'pet',
    title: 'Питомец',
    canActivate: [authGuard],
    loadComponent: () => import('./features/pet/pet-page').then((m) => m.PetPage),
  },
  {
    // Витрина рисунков: все звери, окрасы, состояния и аксессуары.
    path: 'pet/lab',
    title: 'Питомцы',
    loadComponent: () => import('./features/pet/pet-lab').then((m) => m.PetLab),
  },
  {
    path: 'plus',
    title: 'Owlish Plus',
    canActivate: [plusGuard],
    loadComponent: () => import('./features/plus/plus-page').then((m) => m.PlusPage),
  },
  {
    path: 'support',
    title: 'Поддержать Owlish',
    loadComponent: () => import('./features/support/support-page').then((m) => m.SupportPage),
  },
  {
    path: 'profile',
    title: 'Профиль',
    canActivate: [authGuard],
    loadComponent: () => import('./features/profile/profile').then((m) => m.Profile),
  },
  {
    path: 'learn',
    title: 'Занятие',
    canActivate: [authGuard],
    loadComponent: () => import('./features/learn/learn').then((m) => m.Learn),
  },
  {
    path: 'practice',
    canActivate: [authGuard],
    children: [
      { path: '', title: 'Практика', loadComponent: () => import('./features/practice/practice').then((m) => m.Practice) },
      { path: 'match', title: 'Пары', loadComponent: () => import('./features/practice/games').then((m) => m.MatchGame) },
      { path: 'blitz', title: 'Блиц', loadComponent: () => import('./features/practice/games').then((m) => m.BlitzGame) },
      { path: 'scramble', title: 'Собери слово', loadComponent: () => import('./features/practice/games').then((m) => m.ScrambleGame) },
      { path: 'listen', title: 'На слух', loadComponent: () => import('./features/practice/games-extra').then((m) => m.ListenGame) },
      { path: 'spell', title: 'Напиши слово', loadComponent: () => import('./features/practice/games-extra').then((m) => m.SpellGame) },
      { path: 'senses', title: 'Многозначные слова', loadComponent: () => import('./features/practice/senses-game').then((m) => m.SensesGame) },
      { path: 'find-error', title: 'Найди ошибку', loadComponent: () => import('./features/practice/find-error').then((m) => m.FindError) },
      { path: 'subtitles', title: 'Субтитры', loadComponent: () => import('./features/practice/subtitles').then((m) => m.Subtitles) },
    ],
  },
  {
    path: 'reading',
    canActivate: [authGuard],
    children: [
      { path: '', title: 'Чтение', loadComponent: () => import('./features/reading/reading-pages').then((m) => m.ReadingList) },
      { path: 'own', title: 'Свой текст', loadComponent: () => import('./features/reading/reading-pages').then((m) => m.ReadingOwn) },
      { path: ':id', title: 'Чтение', loadComponent: () => import('./features/reading/reading-pages').then((m) => m.ReadingTextPage) },
    ],
  },
  {
    path: 'stats',
    title: 'Статистика',
    canActivate: [authGuard],
    loadComponent: () => import('./features/stats/stats').then((m) => m.Stats),
  },
  {
    path: 'placement',
    title: 'Тест уровня',
    canActivate: [authGuard],
    loadComponent: () => import('./features/placement/placement').then((m) => m.Placement),
  },
  {
    path: 'plan',
    title: 'Моя программа',
    canActivate: [authGuard],
    loadComponent: () => import('./features/placement/plan').then((m) => m.Plan),
  },
  {
    path: 'friends',
    canActivate: [authGuard],
    children: [
      { path: '', title: 'Друзья', loadComponent: () => import('./features/friends/friends-page').then((m) => m.FriendsPage) },
      { path: ':id', title: 'В гостях', loadComponent: () => import('./features/friends/friend-visit').then((m) => m.FriendVisit) },
    ],
  },
  {
    path: 'u/:nickname',
    title: 'Приглашение',
    loadComponent: () => import('./features/friends/invite-page').then((m) => m.InvitePage),
  },
  {
    path: 'grammar',
    canActivate: [authGuard],
    children: [
      { path: '', title: 'Грамматика', loadComponent: () => import('./features/grammar/grammar-pages').then((m) => m.GrammarList) },
      { path: 'practice/mix', title: 'Тренировка', loadComponent: () => import('./features/grammar/grammar-practice').then((m) => m.GrammarPractice) },
      { path: ':slug', title: 'Правило', loadComponent: () => import('./features/grammar/grammar-pages').then((m) => m.GrammarTopicPage) },
      { path: ':slug/practice', title: 'Тренировка', loadComponent: () => import('./features/grammar/grammar-practice').then((m) => m.GrammarPractice) },
    ],
  },
  {
    path: 'dictionary',
    canActivate: [authGuard],
    children: [
      {
        path: '',
        title: 'Словарь',
        loadComponent: () => import('./features/dictionary/dictionary').then((m) => m.Dictionary),
      },
      {
        path: 'improve',
        title: 'Улучшить словарь',
        loadComponent: () => import('./features/dictionary/improve-words').then((m) => m.ImproveWords),
      },
      {
        path: 'import',
        title: 'Импорт слов',
        loadComponent: () => import('./features/dictionary/import-words').then((m) => m.ImportWords),
      },
      {
        path: 'words/new',
        title: 'Новое слово',
        loadComponent: () => import('./features/dictionary/word-form').then((m) => m.WordForm),
      },
      {
        path: 'words/:id',
        title: 'Слово',
        loadComponent: () => import('./features/dictionary/word-form').then((m) => m.WordForm),
      },
      {
        path: 'lexemes/:id',
        title: 'Слово',
        loadComponent: () => import('./features/dictionary/lexeme-details').then((m) => m.LexemeDetails),
      },
    ],
  },
  { path: 'admin', pathMatch: 'full', redirectTo: 'admin/users' },
  {
    path: 'admin/lexemes',
    canActivate: [adminGuard],
    children: [
      {
        path: '',
        title: 'Слова общей базы',
        loadComponent: () => import('./features/admin/lexemes/admin-lexemes').then((m) => m.AdminLexemes),
      },
      {
        path: 'import',
        title: 'Импорт в общую базу',
        data: { mode: 'admin' },
        loadComponent: () => import('./features/dictionary/import-words').then((m) => m.ImportWords),
      },
      {
        path: 'new',
        title: 'Новое слово',
        loadComponent: () => import('./features/admin/lexemes/admin-lexeme-form').then((m) => m.AdminLexemeForm),
      },
      {
        path: ':id',
        title: 'Слово общей базы',
        loadComponent: () => import('./features/admin/lexemes/admin-lexeme-form').then((m) => m.AdminLexemeForm),
      },
    ],
  },
  {
    path: 'admin/mailings',
    canActivate: [adminGuard],
    children: [
      { path: '', title: 'Рассылки', loadComponent: () => import('./features/admin/mailings/admin-mailings').then((m) => m.AdminMailings) },
      { path: 'new', title: 'Новая рассылка', loadComponent: () => import('./features/admin/mailings/admin-mailings').then((m) => m.AdminMailingForm) },
    ],
  },
  {
    path: 'admin/find-error',
    canActivate: [adminGuard],
    children: [
      { path: '', title: 'Найди ошибку', loadComponent: () => import('./features/admin/find-error/admin-find-error').then((m) => m.AdminFindError) },
      { path: 'new', title: 'Новое задание', loadComponent: () => import('./features/admin/find-error/admin-find-error').then((m) => m.AdminFindErrorForm) },
      { path: ':id', title: 'Задание', loadComponent: () => import('./features/admin/find-error/admin-find-error').then((m) => m.AdminFindErrorForm) },
    ],
  },
  {
    path: 'admin/pets',
    canActivate: [adminGuard],
    title: 'Питомцы',
    loadComponent: () => import('./features/admin/pets/admin-pets').then((m) => m.AdminPets),
  },
  {
    path: 'admin/placement',
    canActivate: [adminGuard],
    children: [
      { path: '', title: 'Тест уровня', loadComponent: () => import('./features/admin/placement/admin-placement').then((m) => m.AdminPlacement) },
      { path: 'new', title: 'Новый вопрос', loadComponent: () => import('./features/admin/placement/admin-placement').then((m) => m.AdminPlacementForm) },
      { path: ':id', title: 'Вопрос теста', loadComponent: () => import('./features/admin/placement/admin-placement').then((m) => m.AdminPlacementForm) },
    ],
  },
  {
    path: 'admin/reading',
    canActivate: [adminGuard],
    children: [
      { path: '', title: 'Тексты', loadComponent: () => import('./features/admin/reading/admin-reading').then((m) => m.AdminReading) },
      { path: 'new', title: 'Новый текст', loadComponent: () => import('./features/admin/reading/admin-reading').then((m) => m.AdminReadingForm) },
      { path: ':id', title: 'Текст', loadComponent: () => import('./features/admin/reading/admin-reading').then((m) => m.AdminReadingForm) },
    ],
  },
  {
    path: 'admin/grammar',
    canActivate: [adminGuard],
    children: [
      { path: '', title: 'Грамматика', loadComponent: () => import('./features/admin/grammar/admin-grammar').then((m) => m.AdminGrammar) },
      { path: 'new', title: 'Новая тема', loadComponent: () => import('./features/admin/grammar/admin-grammar-form').then((m) => m.AdminGrammarForm) },
      { path: ':id', title: 'Тема', loadComponent: () => import('./features/admin/grammar/admin-grammar-form').then((m) => m.AdminGrammarForm) },
    ],
  },
  {
    path: 'admin/categories',
    title: 'Категории',
    canActivate: [adminGuard],
    loadComponent: () => import('./features/admin/categories/admin-categories').then((m) => m.AdminCategories),
  },
  {
    path: 'admin/plus',
    title: 'Plus',
    canActivate: [adminGuard],
    loadComponent: () => import('./features/admin/plus/admin-plus').then((m) => m.AdminPlus),
  },
  {
    path: 'admin/users',
    title: 'Пользователи',
    canActivate: [adminGuard],
    loadComponent: () => import('./features/admin/users/admin-users').then((m) => m.AdminUsers),
  },
  { path: '**', redirectTo: '' },
];
