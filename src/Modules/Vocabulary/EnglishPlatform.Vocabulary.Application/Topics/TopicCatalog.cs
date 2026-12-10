namespace EnglishPlatform.Vocabulary.Application.Topics;

/// <summary>
/// Тема общей базы. <c>Sources</c> — тематические категории Викисловаря (Category:en:…), <c>Seeds</c> — слова для
/// поиска близких по смыслу (Datamuse), <c>Aliases</c> — как ещё могут искать тему по-русски.
/// </summary>
public sealed record TopicDefinition(string Slug, string Name, string[] Sources, string[] Seeds, string[] Aliases)
{
    public bool CanLoad => Sources.Length > 0 || Seeds.Length > 0;
}

/// <summary>
/// Каталог тем, по которым можно подгрузить слова из словаря. Слаги стартовых категорий («food», «travel»…) совпадают
/// с теми, что уже есть в базе, — их тоже можно пополнять.
/// </summary>
public static class TopicCatalog
{
    private static TopicDefinition T(string slug, string name, string sources, string seeds = "", string aliases = "") =>
        new(slug, name, Split(sources), Split(seeds), Split(aliases));

    private static string[] Split(string list) => list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public static readonly IReadOnlyList<TopicDefinition> All =
    [
        // Стартовые категории.
        T("everyday", "Повседневное", ""),
        T("food", "Еда", "Foods,Food and drink", aliases: "продукты,питание,блюда"),
        T("travel", "Путешествия", "Travel,Tourism,Hotels", aliases: "туризм,отпуск,отель,гостиница"),
        T("work", "Работа", "Occupations,Business", aliases: "офис,карьера"),
        T("home", "Дом", "Rooms,Furniture", aliases: "квартира,жильё,жилье,быт"),
        T("people", "Люди и отношения", "Family,Personality,Love", aliases: "отношения"),
        T("emotions", "Чувства", "Emotions", aliases: "эмоции,настроение"),
        T("time", "Время", "Time,Calendar,Months,Days of the week", aliases: "дни недели,месяцы,календарь"),
        T("nature", "Природа и погода", "Weather,Landforms,Bodies of water,Plants", aliases: "природа"),
        T("health", "Здоровье", "Medical signs and symptoms,Diseases,Injuries", aliases: "самочувствие,болезнь"),
        T("shopping", "Покупки", "Money", "shopping,store,purchase", "магазин,шопинг"),
        T("communication", "Общение", "Communication,Writing", aliases: "разговор"),

        // Животные.
        T("animals", "Животные", "Animals,Mammals", aliases: "звери,зверь,зоопарк"),
        T("pets", "Домашние питомцы", "Dogs,Cats", "pet", "питомцы,собаки,кошки,животные"),
        T("dogs", "Собаки", "Dogs", aliases: "породы собак,собака"),
        T("cats", "Кошки", "Cats", aliases: "кот,коты,кошка"),
        T("horses", "Лошади", "Horses", aliases: "конный спорт,лошадь"),
        T("birds", "Птицы", "Birds", aliases: "птица"),
        T("fish", "Рыбы", "Fish", aliases: "рыба"),
        T("insects", "Насекомые", "Insects", aliases: "жуки,бабочки"),
        T("reptiles", "Рептилии и земноводные", "Reptiles,Amphibians", aliases: "змеи,ящерицы,лягушки"),
        T("livestock", "Ферма и скот", "Livestock,Agriculture", aliases: "ферма,сельское хозяйство,деревня"),

        // Тело и здоровье.
        T("body", "Части тела", "Body parts,Anatomy", aliases: "тело,анатомия"),
        T("organs", "Внутренние органы", "Organs,Anatomy", aliases: "органы,анатомия"),
        T("bones", "Кости и скелет", "Bones", aliases: "скелет"),
        T("teeth", "Зубы и стоматология", "Teeth,Dentistry", aliases: "стоматолог,зубной врач"),
        T("skin", "Кожа", "Skin", aliases: "уход за кожей"),
        T("diseases", "Болезни и симптомы", "Diseases,Medical signs and symptoms", aliases: "симптомы,болезни"),
        T("medicine", "Медицина и больница", "Medicine,Pharmacology,Medical equipment", "hospital,doctor", "врач,больница,лекарства,аптека"),
        T("nutrition", "Питание и диеты", "Nutrition,Diets,Vitamins", aliases: "диета,витамины,пп"),
        T("fitness", "Фитнес и йога", "Exercise,Yoga", "workout,gym", "спортзал,тренировка,йога"),
        T("hygiene", "Гигиена", "Hygiene,Toiletries", aliases: "ванная,душ"),

        // Красота и одежда.
        T("beauty", "Косметика и макияж", "Cosmetics,Perfumes", "makeup,cosmetics", "макияж,косметика,бьюти,красота,духи"),
        T("manicure", "Маникюр и ногти", "", "manicure,pedicure,nail polish", "ногти,педикюр,маникюр,нейл"),
        T("hair", "Волосы и причёски", "Hair,Hairdressing", "hairstyle,haircut", "причёска,прическа,парикмахер,стрижка"),
        T("spa", "Массаж и спа", "Massage", "spa,massage", "массаж,спа,салон красоты"),
        T("fashion", "Мода", "Fashion", aliases: "стиль"),
        T("clothes", "Одежда", "Clothing", aliases: "вещи,гардероб"),
        T("shoes", "Обувь", "Footwear", aliases: "туфли,кроссовки"),
        T("jewelry", "Украшения и камни", "Jewelry,Gems", aliases: "драгоценности,ювелирка,бижутерия"),
        T("fabrics", "Ткани и шитьё", "Fabrics,Sewing", aliases: "шитьё,шитье,ткань"),
        T("crafts", "Рукоделие", "Knitting,Crafts,Sewing", aliases: "вязание,хендмейд"),

        // Еда.
        T("fruits", "Фрукты и ягоды", "Fruits", aliases: "фрукты,ягоды"),
        T("vegetables", "Овощи", "Vegetables", aliases: "овощ"),
        T("spices", "Травы и специи", "Herbs,Spices", aliases: "специи,приправы,травы"),
        T("meat", "Мясо", "Meats", aliases: "мясо"),
        T("seafood", "Морепродукты", "Seafood", aliases: "рыба"),
        T("dairy", "Молочные продукты", "Dairy products", aliases: "молоко,сыр"),
        T("bakery", "Хлеб и выпечка", "Breads", "pastry,bakery", "выпечка,пекарня"),
        T("desserts", "Десерты и сладости", "Desserts", "sweets,candy", "сладкое,торты,конфеты"),
        T("drinks", "Напитки", "Beverages,Coffee,Tea", aliases: "кофе,чай"),
        T("alcohol", "Алкоголь и бар", "Alcoholic beverages", "bar", "бар,вино,пиво,коктейли"),
        T("cooking", "Кулинария", "Cooking", "recipe", "готовка,рецепты,готовить"),
        T("kitchen", "Кухня и посуда", "Kitchenware,Cutlery", aliases: "посуда"),
        T("restaurant", "Ресторан и кафе", "Restaurants", "cafe,waiter", "кафе,официант,ресторан"),

        // Дом и природа.
        T("furniture", "Мебель", "Furniture", aliases: "интерьер"),
        T("rooms", "Комнаты и здания", "Rooms,Buildings", aliases: "здания,комнаты"),
        T("architecture", "Архитектура", "Architecture"),
        T("tools", "Инструменты", "Tools", aliases: "ремонт"),
        T("cleaning", "Уборка и стирка", "Cleaning,Laundry", aliases: "уборка,стирка"),
        T("construction", "Строительство", "Construction", aliases: "стройка,ремонт"),
        T("plants", "Растения и деревья", "Plants,Trees", aliases: "деревья,растения"),
        T("flowers", "Цветы", "Flowers", aliases: "цветок,букет"),
        T("garden", "Сад и огород", "Plants,Vegetables", "gardening,garden", "дача,огород,сад"),
        T("weather", "Погода", "Weather", aliases: "климат"),
        T("geography", "География", "Geography,Landforms,Bodies of water", aliases: "горы,реки,моря"),
        T("space", "Космос", "Space,Astronomy,Planets", aliases: "планеты,астрономия,вселенная"),
        T("ecology", "Экология и энергия", "Energy", "environment,pollution,recycling", "экология,окружающая среда,энергия"),
        T("metals", "Металлы и минералы", "Metals,Gems", aliases: "металлы,минералы"),

        // Транспорт и путешествия.
        T("transport", "Транспорт", "Transport,Vehicles", aliases: "машины,автобус"),
        T("cars", "Автомобили", "Automobiles", "car,driving", "машина,авто,вождение"),
        T("airport", "Самолёты и аэропорт", "Aviation", "airport,flight", "аэропорт,самолет,самолёт,перелет,перелёт"),
        T("trains", "Поезда и железная дорога", "Rail transportation", aliases: "поезд,вокзал,метро"),
        T("sea", "Море и корабли", "Nautical", "ship,boat", "корабль,яхта,море"),
        T("camping", "Поход и кемпинг", "", "camping,hiking,tent", "поход,палатка,кемпинг,туризм"),
        T("hunting", "Рыбалка и охота", "Fishing,Hunting", aliases: "рыбалка,охота"),

        // Спорт и досуг.
        T("sports", "Спорт", "Sports", aliases: "спортивный"),
        T("football", "Футбол", "", "football,soccer", "футбол"),
        T("basketball", "Баскетбол", "Basketball"),
        T("tennis", "Теннис", "Tennis"),
        T("martial-arts", "Единоборства", "Martial arts", aliases: "бокс,карате,борьба"),
        T("swimming", "Плавание", "Swimming", aliases: "бассейн"),
        T("games", "Игры", "Games,Board games,Card games", aliases: "настольные игры,карты"),
        T("video-games", "Видеоигры", "Video games", aliases: "компьютерные игры,гейминг,геймер"),
        T("toys", "Игрушки", "Toys"),
        T("music", "Музыка", "Music", aliases: "песни"),
        T("instruments", "Музыкальные инструменты", "Musical instruments", aliases: "гитара,пианино"),
        T("dance", "Танцы", "Dance", aliases: "танец"),
        T("theater", "Театр", "Theater", aliases: "спектакль"),
        T("cinema", "Кино", "Film", aliases: "фильмы,кинотеатр"),
        T("tv", "Телевидение", "Television", aliases: "сериалы,тв"),
        T("photo", "Фотография", "Photography", aliases: "фото,фотограф"),
        T("art", "Искусство и живопись", "Art,Painting", aliases: "живопись,рисование,художник"),
        T("literature", "Литература и поэзия", "Literature,Poetry", aliases: "книги,стихи,поэзия"),
        T("holidays", "Праздники", "Holidays,Christmas", aliases: "новый год,рождество,день рождения"),
        T("wedding", "Свадьба и любовь", "Love", "wedding,marriage", "свадьба,любовь,брак"),
        T("family", "Семья", "Family", aliases: "родственники,родители"),
        T("children", "Дети", "Children", "baby,parenting", "ребенок,ребёнок,малыш,материнство"),
        T("personality", "Характер", "Personality", aliases: "черты характера,личность"),
        T("sounds", "Звуки", "Sounds"),
        T("colors", "Цвета", "Colors", aliases: "цвет"),
        T("shapes", "Фигуры и формы", "Shapes", aliases: "геометрия"),

        // Учёба и наука.
        T("education", "Образование и школа", "Education", "school,university", "школа,университет,учеба,учёба"),
        T("math", "Математика", "Mathematics"),
        T("physics", "Физика", "Physics"),
        T("chemistry", "Химия", "Chemistry"),
        T("biology", "Биология", "Biology"),
        T("languages", "Языки и грамматика", "Linguistics,Grammar", aliases: "лингвистика,грамматика"),
        T("psychology", "Психология", "Psychology", aliases: "психолог"),
        T("philosophy", "Философия", "Philosophy"),

        // Технологии.
        T("computers", "Компьютеры и IT", "Computing,Software", aliases: "айти,it,компьютер"),
        T("internet", "Интернет и соцсети", "Internet", "social media", "соцсети,сайты"),
        T("programming", "Программирование", "Programming", aliases: "код,разработка"),
        T("electronics", "Электроника", "Electronics", aliases: "гаджеты"),
        T("phone", "Телефон и связь", "Telephony", aliases: "смартфон,звонок"),

        // Работа и общество.
        T("professions", "Профессии", "Occupations", aliases: "профессия"),
        T("business", "Бизнес и маркетинг", "Business,Marketing", aliases: "маркетинг,продажи,предприниматель"),
        T("finance", "Финансы и банк", "Finance,Money,Banking", aliases: "деньги,банк,инвестиции"),
        T("economics", "Экономика и налоги", "Economics,Taxation", aliases: "налоги"),
        T("insurance", "Страхование", "Insurance"),
        T("real-estate", "Недвижимость", "Real estate", aliases: "аренда,ипотека"),
        T("stationery", "Канцелярия", "Stationery", aliases: "канцтовары"),
        T("law", "Право и закон", "Law", aliases: "юрист,суд,закон"),
        T("crime", "Преступления и полиция", "Crime", "police", "полиция,криминал,детектив"),
        T("military", "Армия и оружие", "Military,Weapons", aliases: "армия,оружие,война"),
        T("politics", "Политика", "Politics,Government", aliases: "правительство,выборы"),
        T("religion", "Религия", "Religion", aliases: "церковь"),
        T("mythology", "Мифология и фэнтези", "Mythology,Fantasy", aliases: "фэнтези,мифы,сказки,магия"),
        T("news", "СМИ и журналистика", "Journalism", "news", "новости,журналистика"),
    ];

    private static readonly Dictionary<string, TopicDefinition> BySlug = All.ToDictionary(t => t.Slug, StringComparer.OrdinalIgnoreCase);

    public static TopicDefinition? Find(string slug) => BySlug.GetValueOrDefault(slug);
}
