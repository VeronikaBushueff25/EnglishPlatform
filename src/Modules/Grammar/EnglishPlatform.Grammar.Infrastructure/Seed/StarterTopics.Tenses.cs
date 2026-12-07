using EnglishPlatform.Grammar.Domain;

namespace EnglishPlatform.Grammar.Infrastructure.Seed;

/// <summary>Времена: настоящее, прошедшее, perfect, будущее (A1–B1).</summary>
internal static partial class StarterTopics
{
    private static readonly GrammarTopicData[] Tenses =
    [
        new(
            "present-continuous",
            "Present Continuous: происходит сейчас",
            "A1",
            "am/is/are + глагол с -ing — действие идёт прямо сейчас или в этот период: I'm reading. She is working from home this week. Ещё так говорят о договорённостях на ближайшее будущее: We're meeting at six.",
            """
            Форма: I am working, he/she/it is working, you/we/they are working. Отрицание: I'm not working, he isn't.
            Вопрос: Are you working? What is she doing?

            Когда: прямо сейчас (Look! It's raining), временно (I'm living with my parents this month), меняется
            (Prices are going up), договорились на будущее (I'm seeing the dentist on Friday).

            Правописание: make → making (e уходит), run → running (удвоение), lie → lying.

            Глаголы состояния обычно не ставят в continuous: know, like, love, want, need, believe, understand,
            belong. I know (не «I'm knowing»).
            """,
            [
                Ok("Look! The baby is sleeping.", "Смотри, малыш спит."),
                Ok("What are you doing?", "Что ты делаешь?"),
                No("What do you do now?"),
                Ok("We're having dinner with Tom tonight.", "Сегодня вечером мы ужинаем с Томом."),
            ],
            300,
            SectionTenses,
            [
                Q("Be quiet! The baby ___.", "is sleeping", "sleeps|sleeping|are sleeping", "Прямо сейчас — is sleeping."),
                Q("They ___ football at the moment.", "are playing", "play|is playing|playing", "at the moment — Present Continuous."),
                Q("I ___ to music right now.", "am listening", "listen|listening|is listening", "I — am + -ing."),
                Q("___ you watching TV?", "Are", "Do|Is|Does", "Вопрос в continuous — am/is/are."),
                Q("She ___ in a hotel this week.", "is staying", "stays|staying|is stay", "Временная ситуация — continuous."),
                Q("Why ___ you ___?", "are … running", "do … running|are … run|is … running", "are you running — вопрос в continuous."),
                Q("I ___ what you mean.", "understand", "am understanding|understanding|understands", "understand — глагол состояния, без -ing."),
                Q("We ___ our friends tomorrow evening.", "are meeting", "meet|meeting|are meet", "Договорённость на будущее — Present Continuous."),
            ]),
        new(
            "simple-vs-continuous",
            "Present Simple или Present Continuous",
            "A2",
            "Present Simple — обычно, всегда, регулярно: I work in an office. Present Continuous — сейчас или временно: I'm working at home today. Подсказки: every day, usually, often → Simple; now, at the moment, today, this week → Continuous.",
            """
            Сравните: He drives to work (обычно). He is driving now, so he can't answer (сейчас).
            I live in Moscow (постоянно). I'm living in a hostel until I find a flat (временно).

            Глаголы состояния — только Simple: I know, I want, I need, it seems, it belongs to me.
            Некоторые меняют смысл: I think it's good (мнение) — I'm thinking about it (обдумываю);
            I have a car (владею) — I'm having lunch (ем).
            """,
            [
                Ok("I usually walk to work, but today I'm taking a taxi.", "Обычно я хожу пешком, но сегодня еду на такси."),
                Ok("I think you're right.", "Думаю, ты прав."),
                No("I'm thinking you're right."),
                Ok("She's having a shower.", "Она в душе."),
            ],
            310,
            SectionTenses,
            [
                Q("He usually ___ tea, but today he's drinking coffee.", "drinks", "is drinking|drink|drinking", "usually — Present Simple."),
                Q("Listen! Somebody ___ at the door.", "is knocking", "knocks|knock|knocking", "Listen! — прямо сейчас."),
                Q("I ___ this song. It's great!", "love", "am loving|loving|loves", "love — глагол состояния."),
                Q("Water ___ at 0 degrees.", "freezes", "is freezing|freeze|freezing", "Факт — Simple."),
                Q("Sorry, I can't talk. I ___.", "am driving", "drive|drives|driving", "Сейчас — Continuous."),
                Q("What ___ you think of my new hat?", "do", "are|is|does", "think = мнение — Simple: What do you think…?"),
                Q("She ___ a lot of books every year.", "reads", "is reading|read|reading", "every year — регулярно."),
                Q("We ___ to a new flat this month.", "are moving", "move|moves|moving", "Временно, сейчас — continuous."),
            ]),
        new(
            "past-simple",
            "Past Simple: что было",
            "A2",
            "Законченное действие в прошлом, обычно с указанием когда: I visited Rome in 2019. Правильные глаголы получают -ed, неправильные нужно запомнить (go → went, see → saw). Вопрос и отрицание — с did, а глагол возвращается в начальную форму: Did you see it? I didn't go.",
            """
            Подсказки: yesterday, last week, in 2010, two days ago, when I was a child.

            Правописание -ed: like → liked, stop → stopped, study → studied, play → played.

            Частые неправильные: be → was/were, have → had, do → did, go → went, see → saw, take → took, make → made,
            get → got, come → came, buy → bought, think → thought, say → said, tell → told.

            Did уже показывает прошлое, поэтому второй раз время не ставим: Did you buy? (не «Did you bought?»),
            She didn't come.
            """,
            [
                Ok("We went to the seaside last summer.", "Прошлым летом мы ездили на море."),
                Ok("Did you enjoy the film?", "Тебе понравился фильм?"),
                No("Did you enjoyed the film?"),
                Ok("I didn't see him yesterday.", "Я не видел его вчера."),
            ],
            320,
            SectionTenses,
            [
                Q("I ___ a new phone last week.", "bought", "buyed|buy|have bought", "buy → bought; last week — Past Simple."),
                Q("She ___ to the party yesterday.", "didn't come", "didn't came|not came|don't come", "didn't + начальная форма."),
                Q("___ you call him yesterday?", "Did", "Do|Have|Were", "Вопрос в прошлом — did."),
                Q("We ___ in Spain two years ago.", "were", "was|are|have been", "we — were; ago — Past Simple."),
                Q("He ___ the bus this morning.", "missed", "misses|has missed|miss", "Законченное действие сегодня утром — Past Simple."),
                Q("They ___ the match last night.", "won", "winned|win|have won", "win → won."),
                Q("When ___ you arrive?", "did", "have|do|were", "When — Past Simple, не perfect."),
                Q("I ___ my homework and went to bed.", "finished", "finish|have finished|finishing", "Цепочка прошлых событий — Past Simple."),
            ]),
        new(
            "past-continuous",
            "Past Continuous: что происходило",
            "A2",
            "was/were + -ing — действие было в процессе в какой-то момент прошлого: At 8 pm I was having dinner. Часто вместе с Past Simple: длинное действие (Continuous) прерывается коротким (Simple): I was cooking when the phone rang.",
            """
            Форма: I/he/she/it was working, you/we/they were working.

            Процесс в момент прошлого: What were you doing at midnight?

            Фон и событие: While I was walking home, I met an old friend. When she called, I was taking a shower.

            Два одновременных процесса: While I was reading, my husband was watching TV.

            Цепочка событий друг за другом — только Past Simple: She opened the door, came in and sat down.
            """,
            [
                Ok("I was sleeping when you called.", "Я спал, когда ты позвонил."),
                Ok("What were you doing at 10 pm?", "Что ты делал в 10 вечера?"),
                Ok("While they were playing, it started to rain.", "Пока они играли, начался дождь."),
                No("When the phone was ringing, I cooked."),
            ],
            330,
            SectionTenses,
            [
                Q("I ___ TV when the lights went out.", "was watching", "watched|were watching|am watching", "Длинное действие, которое прервали, — Past Continuous."),
                Q("When I arrived, they ___ dinner.", "were having", "had|was having|have", "Процесс в момент прихода; they — were."),
                Q("She fell while she ___.", "was skiing", "skied|skiing|is skiing", "while + процесс — Past Continuous."),
                Q("What ___ you doing at 9 o'clock?", "were", "did|was|are", "you — were doing."),
                Q("He ___ his leg while he was playing football.", "broke", "was breaking|breaks|broken", "Короткое событие — Past Simple."),
                Q("At midnight we ___ still working.", "were", "was|did|are", "we — were."),
                Q("The sun ___ and birds were singing.", "was shining", "shone|shines|is shining", "Фон, описание — Past Continuous."),
                Q("I ___ the door, took off my coat and sat down.", "opened", "was opening|open|have opened", "Цепочка событий — Past Simple."),
            ]),
        new(
            "present-perfect",
            "Present Perfect: опыт и результат",
            "A2",
            "have/has + третья форма глагола (V3). Говорим о результате к настоящему моменту (I've lost my keys — сейчас их нет), об опыте за жизнь (Have you ever been to London?) и о периоде, который ещё длится (I've known her for ten years). Точное время в прошлом — не с perfect.",
            """
            Форма: I/you/we/they have done, he/she/it has done. Сокращения: I've, she's. Вопрос: Have you seen…?
            Отрицание: I haven't finished.

            Подсказки: ever, never, already, yet, just, so far, recently, this week (неделя ещё идёт).
            I've just had lunch. Have you finished yet? I haven't decided yet. She's already left.

            for и since: for — сколько длится (for two years), since — с какого момента (since 2020, since Monday).

            С yesterday, last year, ago, in 2015, when… — только Past Simple: I saw him yesterday.

            been и gone: He has been to Paris (был и вернулся). He has gone to Paris (уехал и сейчас там).
            """,
            [
                Ok("I've lost my keys.", "Я потерял ключи (и сейчас их нет)."),
                Ok("Have you ever tried sushi?", "Ты когда-нибудь пробовал суши?"),
                Ok("She has lived here since 2018.", "Она живёт здесь с 2018 года."),
                No("I have seen him yesterday."),
            ],
            340,
            SectionTenses,
            [
                Q("I ___ never ___ to Japan.", "have … been", "did … go|was … being|have … went", "Опыт за жизнь — have been."),
                Q("She ___ just ___ a cake.", "has … made", "have … made|has … make|is … made", "she — has + V3."),
                Q("___ you finished your homework yet?", "Have", "Did|Are|Do", "yet в вопросе — Present Perfect."),
                Q("We have lived here ___ ten years.", "for", "since|during|from", "Длительность — for."),
                Q("He has worked here ___ 2019.", "since", "for|from|in", "С какого момента — since."),
                Q("I ___ my wallet. I can't find it anywhere.", "have lost", "lost|lose|had lost", "Результат сейчас — Present Perfect."),
                Q("They haven't arrived ___.", "yet", "already|just|ever", "В отрицании — yet."),
                Q("Where's Tom? — He ___ to the shop.", "has gone", "has been|went to|is gone", "Ушёл и ещё не вернулся — has gone."),
            ]),
        new(
            "perfect-vs-past",
            "Present Perfect или Past Simple",
            "B1",
            "Если названо или понятно время в прошлом — Past Simple: I met her in 2015. Если время не важно, а важен результат или опыт к сегодняшнему дню — Present Perfect: I've met her before. Вопросы со When — всегда Past Simple.",
            """
            Present Perfect связывает прошлое с настоящим: I've broken my arm (рука сейчас в гипсе). Past Simple
            отрезает прошлое: I broke my arm when I was ten.

            Период ещё длится — perfect: I've drunk three coffees today. Период закончился — past: I drank three coffees
            yesterday.

            Разговор часто начинается с perfect и переходит в past: Have you ever been to Italy? — Yes, I went there
            last year. It was amazing.

            Человек, которого уже нет, — past: Shakespeare wrote many plays (не «has written»).
            """,
            [
                Ok("I've seen this film. I saw it last week.", "Я смотрел этот фильм — на прошлой неделе."),
                Ok("When did you arrive?", "Когда ты приехал?"),
                No("When have you arrived?"),
                Ok("She has worked here for five years.", "Она работает здесь пять лет (и сейчас)."),
                Ok("She worked here for five years.", "Она проработала здесь пять лет (больше не работает)."),
            ],
            350,
            SectionTenses,
            [
                Q("I ___ him at a party last Saturday.", "met", "have met|meet|had met", "Названо время — Past Simple."),
                Q("___ you ever ___ snails?", "Have … eaten", "Did … ate|Have … ate|Did … eaten", "Опыт с ever — Present Perfect."),
                Q("When ___ you ___ your job?", "did … start", "have … started|did … started|have … start", "When — Past Simple."),
                Q("I ___ three cups of coffee today.", "have drunk", "drank|drink|had drunk", "today ещё не закончился — perfect."),
                Q("Mozart ___ over 600 works.", "wrote", "has written|writes|had wrote", "Человека уже нет — Past Simple."),
                Q("We ___ to Paris in 2019.", "went", "have gone|have been|go", "Год назван — Past Simple."),
                Q("Look! I ___ my finger.", "have cut", "cut|cutted|had cut", "Результат виден сейчас — perfect."),
                Q("She ___ here since she was a child.", "has lived", "lived|lives|is living", "since + длится до сих пор — Present Perfect."),
            ]),
        new(
            "present-perfect-continuous",
            "Present Perfect Continuous: как долго",
            "B1",
            "have/has been + -ing — действие началось в прошлом и продолжается до сих пор (или только что закончилось и видны следы): I've been waiting for an hour. You're wet — have you been running? Вопрос «как долго» — How long have you been…?",
            """
            Форма: I have been working, she has been working.

            Длительность: How long have you been learning English? — I've been learning it for three years.

            Следы недавнего процесса: Your eyes are red. Have you been crying?

            Сколько сделано — Present Perfect: I've written three emails. Как долго — continuous: I've been writing emails
            all morning.

            Глаголы состояния — без continuous: I've known him for years (не «I've been knowing»).
            """,
            [
                Ok("I've been waiting for you for 20 minutes!", "Я жду тебя уже 20 минут!"),
                No("I'm waiting for you for 20 minutes!"),
                Ok("How long have you been living here?", "Как долго ты здесь живёшь?"),
                Ok("She's tired because she's been working all day.", "Она устала, потому что весь день работала."),
            ],
            360,
            SectionTenses,
            [
                Q("I ___ for the bus for half an hour.", "have been waiting", "am waiting|wait|waited", "Длится до сих пор — Present Perfect Continuous."),
                Q("How long ___ you been learning Spanish?", "have", "are|did|do", "How long have you been…?"),
                Q("Your hands are dirty. What ___ you been doing?", "have", "are|did|had", "Следы недавнего процесса."),
                Q("She ___ English since 2020.", "has been studying", "is studying|studies|studied", "since + до сих пор — perfect continuous."),
                Q("I've ___ him for ten years.", "known", "been knowing|knew|know", "know — глагол состояния, просто Present Perfect."),
                Q("It ___ all day. The streets are wet.", "has been raining", "is raining|rains|rained", "Весь день и до сих пор — has been raining."),
                Q("I've written ___ emails this morning.", "five", "been five|for five|since five", "Сколько сделано — обычный Present Perfect: I've written five emails."),
                Q("They ___ for two hours. Let's give them a break.", "have been working", "are working|work|worked", "Как долго — perfect continuous."),
            ]),
        new(
            "past-perfect",
            "Past Perfect: раньше другого прошлого",
            "B1",
            "had + V3 — действие случилось раньше другого момента в прошлом: When I arrived, the film had already started (сначала начался фильм, потом пришёл я). Если события идут по порядку, Past Perfect не нужен.",
            """
            Форма одна для всех: had done (I'd done). Отрицание: hadn't done.

            Сравните: When I got to the station, the train left (поезд ушёл при мне). When I got to the station, the train
            had left (ушёл раньше, я опоздал).

            Часто с already, just, never, by the time, before, after: By the time we arrived, everyone had gone home.
            I had never seen the sea before that trip.

            В третьем типе условных предложений и в косвенной речи: If I had known… She said she had lost her key.
            """,
            [
                Ok("When we got there, the shop had closed.", "Когда мы пришли, магазин уже закрылся."),
                Ok("I had never flown before 2010.", "До 2010 года я ни разу не летал."),
                Ok("She was upset because she had lost her phone.", "Она расстроилась, потому что потеряла телефон."),
            ],
            370,
            SectionTenses,
            [
                Q("When I arrived, the meeting ___ already ___.", "had … started", "has … started|was … started|had … start", "Раньше момента прихода — Past Perfect."),
                Q("I couldn't get in because I ___ my keys.", "had lost", "lost|have lost|was losing", "Потерял раньше, чем не смог войти."),
                Q("By the time we got to the cinema, the film ___.", "had begun", "began|has begun|begins", "by the time — Past Perfect."),
                Q("She ___ never ___ snow before she moved to Canada.", "had … seen", "has … seen|did … see|had … saw", "Опыт до момента в прошлом."),
                Q("He told me he ___ the film before.", "had seen", "saw|has seen|sees", "Косвенная речь о более раннем событии."),
                Q("After she ___ dinner, she went for a walk.", "had had", "has had|had|have had", "Сначала поужинала — had had."),
                Q("I woke up, got dressed and ___ breakfast.", "had", "had had|have had|was having", "События по порядку — Past Simple."),
                Q("They were hungry because they ___ all day.", "hadn't eaten", "didn't eat|haven't eaten|weren't eating", "Причина раньше момента — Past Perfect."),
            ]),
        new(
            "used-to",
            "Used to: раньше было, а теперь нет",
            "B1",
            "used to + глагол — привычка или состояние в прошлом, которых больше нет: I used to smoke (раньше курил, теперь нет). Вопрос и отрицание — с did и use без d: Did you use to…? I didn't use to like coffee. Не путать с be used to + -ing — «привык»: I'm used to getting up early.",
            """
            Прошлые привычки: We used to go to the seaside every summer. Состояния: There used to be a cinema here.

            В вопросе и отрицании — use: Did you use to play football? She didn't use to wear glasses.

            would тоже говорит о повторяющихся действиях в прошлом (When I was a child, we would play outside), но не о
            состояниях: нельзя «I would have long hair».

            be used to + -ing / существительное — привык: I'm used to the cold. get used to — привыкать:
            You'll get used to driving on the left.
            """,
            [
                Ok("I used to live in Kazan.", "Раньше я жил в Казани."),
                Ok("Did you use to have long hair?", "У тебя раньше были длинные волосы?"),
                No("Did you used to have long hair?"),
                Ok("I'm used to working at night.", "Я привык работать по ночам."),
            ],
            380,
            SectionTenses,
            [
                Q("I ___ play tennis, but now I don't.", "used to", "use to|was used to|am used to", "Раньше, теперь нет — used to."),
                Q("Did you ___ live in London?", "use to", "used to|using to|uses to", "После did — use to."),
                Q("There ___ a cinema on this street.", "used to be", "used to being|use to be|was used to be", "Состояние в прошлом."),
                Q("She didn't ___ like vegetables.", "use to", "used to|uses to|using", "После didn't — use to."),
                Q("I'm used to ___ up early.", "getting", "get|got|gets", "be used to + -ing — привык."),
                Q("You'll soon get used to ___ here.", "living", "live|lived|lives", "get used to + -ing."),
                Q("When I was young, I ___ go fishing with my dad.", "would", "was|am used to|use", "Повторяющиеся действия в прошлом — would или used to."),
                Q("He ___ have a beard.", "used to", "would|is used to|use to", "Состояние (внешность) — только used to, не would."),
            ]),
        new(
            "future-forms",
            "Будущее: will, going to, Present Continuous",
            "A2",
            "will — решили прямо сейчас, обещание, прогноз-мнение: I'll help you. going to — план, намерение, решение принято раньше, или прогноз по признакам: I'm going to buy a car. Look at the clouds — it's going to rain. Present Continuous — договорённость с временем: I'm meeting Anna tomorrow.",
            """
            will + глагол: спонтанное решение (The phone is ringing. — I'll get it!), обещание (I'll call you), предложение
            (I'll carry that), мнение о будущем (I think she'll win). Отрицание — won't.

            be going to + глагол: намерение (We're going to move next year), прогноз, когда уже видно (Be careful!
            You're going to fall!).

            Present Continuous: о том, что уже договорено, часто с временем и местом: We're flying to Rome on Friday.

            Present Simple — расписания: The train leaves at 7:15.
            """,
            [
                Ok("I'm tired. — I'll make you a coffee.", "Я устал. — Сделаю тебе кофе."),
                Ok("We're going to paint the kitchen.", "Мы собираемся покрасить кухню."),
                Ok("Look at the sky! It's going to rain.", "Посмотри на небо — сейчас пойдёт дождь."),
                Ok("I'm seeing the doctor at 4.", "В 4 я иду к врачу."),
            ],
            400,
            SectionFuture,
            [
                Q("It's cold in here. — I ___ close the window.", "'ll", "'m going to|close|'m closing", "Решение прямо сейчас — will."),
                Q("I've decided. I ___ learn Japanese.", "am going to", "will|learn|am learning to", "Решение уже принято — going to."),
                Q("Look out! You ___ hit that car!", "are going to", "will|hit|are hitting", "Видно по признакам — going to."),
                Q("I think Brazil ___ the World Cup.", "will win", "is winning|wins|win", "Мнение о будущем — will."),
                Q("We ___ dinner with the Smiths on Saturday.", "are having", "will have|have|has", "Договорённость — Present Continuous."),
                Q("The plane ___ at 6:30 tomorrow morning.", "leaves", "will leaving|is leave|leave", "Расписание — Present Simple."),
                Q("Don't worry, I ___ tell anyone.", "won't", "don't|am not|willn't", "Обещание в отрицании — won't."),
                Q("___ you help me with this box?", "Will", "Are|Do|Going", "Просьба — Will you…?"),
            ]),
        new(
            "time-clauses",
            "When, if, after, until: будущее без will",
            "B1",
            "После when, if, after, before, as soon as, until о будущем говорят в настоящем времени: I'll call you when I get home (не «when I will get»). will остаётся в другой части предложения.",
            """
            Главная часть — будущее, часть с when/if — настоящее: If it rains, we'll stay at home. As soon as she arrives,
            we'll start.

            Можно и Present Perfect, когда важно, что действие закончится: I'll lend you the book after I've read it.

            Ловушка: when в вопросе «когда?» — это не придаточное, там will нужен: When will you be back?
            """,
            [
                Ok("I'll phone you when I arrive.", "Я позвоню, когда приеду."),
                No("I'll phone you when I will arrive."),
                Ok("Wait here until I come back.", "Подожди здесь, пока я не вернусь."),
                Ok("When will they finish?", "Когда они закончат?"),
            ],
            410,
            SectionFuture,
            [
                Q("I'll text you when I ___ at the station.", "arrive", "will arrive|arrived|am arriving to", "После when о будущем — Present Simple."),
                Q("If it ___ tomorrow, we'll cancel the picnic.", "rains", "will rain|rained|rain", "После if — настоящее."),
                Q("We won't start until everyone ___.", "is here", "will be here|was here|be here", "until + настоящее."),
                Q("As soon as I ___ the report, I'll send it.", "finish", "will finish|finished|am finish", "as soon as + настоящее."),
                Q("When ___ you be back?", "will", "do|are|did", "Вопрос «когда?» — will нужен."),
                Q("She'll be happy when she ___ the news.", "hears", "will hear|heard|hear", "when + Present Simple."),
                Q("Don't go out before you ___ your homework.", "have finished", "will finish|finished|will have finished", "before + Present Perfect — когда закончишь."),
                Q("I ___ you as soon as I know.", "'ll tell", "tell|told|am telling", "Главная часть — will."),
            ]),
    ];
}
