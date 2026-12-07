using EnglishPlatform.Grammar.Domain;

namespace EnglishPlatform.Grammar.Infrastructure.Seed;

/// <summary>Основы, существительные, прилагательные, модальные глаголы, вопросы и предлоги (A1–A2).</summary>
internal static partial class StarterTopics
{
    private static readonly GrammarTopicData[] Basics =
    [
        new(
            "to-be",
            "Глагол to be: am, is, are",
            "A1",
            "to be — «быть, являться, находиться». В настоящем времени три формы: I am, he/she/it is, you/we/they are. По-русски глагол часто пропускают («Я студент»), а в английском он нужен: I am a student.",
            """
            В английском предложении всегда есть глагол. Если по-русски его нет («Он дома», «Мы готовы»), почти всегда
            нужен to be: He is at home. We are ready.

            Формы: I am (I'm), he/she/it is (he's), you/we/they are (they're). В прошлом: I/he/she/it was, you/we/they were.

            Отрицание — not после глагола: I'm not tired, she isn't here. Вопрос — глагол в начало: Are you ready? Is it far?
            """,
            [
                Ok("I am a student.", "Я студент."),
                No("I student."),
                Ok("She is at work.", "Она на работе."),
                Ok("Are they ready?", "Они готовы?"),
                Ok("We were at home yesterday.", "Вчера мы были дома."),
            ],
            100,
            SectionBasics,
            [
                Q("My sister ___ a nurse.", "is", "are|am|be", "she (my sister) — is."),
                Q("They ___ from Italy.", "are", "is|am|be", "they — are."),
                Q("I ___ hungry.", "am", "is|are|be", "I — am."),
                Q("___ you tired?", "Are", "Is|Am|Do", "Вопрос с to be: глагол в начало. you — are."),
                Q("The keys ___ on the table.", "are", "is|am|—", "keys — множественное число: are. По-русски глагола нет, но в английском он нужен."),
                Q("He ___ at home yesterday.", "was", "were|is|be", "Прошлое: he — was."),
                Q("We ___ late for the lesson yesterday.", "were", "was|are|been", "Прошлое: we — were."),
                Q("It ___ not cold today.", "is", "are|am|does", "Отрицание с to be — без do: it is not (isn't)."),
            ]),
        new(
            "present-simple",
            "Present Simple: регулярные действия",
            "A1",
            "Present Simple — то, что бывает обычно, регулярно или всегда: I work in Moscow. She drinks coffee every morning. С he/she/it к глаголу добавляется -s. Вопрос и отрицание строятся с do/does: Do you like tea? He doesn't smoke.",
            """
            Present Simple нужен для привычек, фактов и расписаний: I get up at 7. Water boils at 100 degrees.
            The train leaves at 9.

            С he/she/it глагол получает -s или -es: work → works, go → goes, watch → watches, study → studies.

            Вопрос: Do/Does + подлежащее + глагол без -s: Do you live here? Does she work on Fridays?
            Отрицание: don't/doesn't + глагол без -s: I don't know. He doesn't like fish. -s уже «ушла» в does,
            поэтому «He doesn't likes» — ошибка.

            Слова-подсказки: always, usually, often, sometimes, never, every day, on Mondays.
            """,
            [
                Ok("She works in a hospital.", "Она работает в больнице."),
                No("She work in a hospital."),
                Ok("Do you speak English?", "Ты говоришь по-английски?"),
                Ok("He doesn't eat meat.", "Он не ест мясо."),
                No("He doesn't eats meat."),
            ],
            110,
            SectionBasics,
            [
                Q("She ___ to work by bus.", "goes", "go|going|gos", "she — глагол с -es: goes."),
                Q("They ___ in a big house.", "live", "lives|living|is live", "they — без -s."),
                Q("___ your brother play tennis?", "Does", "Do|Is|Are", "Вопрос с he/she/it — does."),
                Q("I ___ like horror films.", "don't", "doesn't|not|am not", "Отрицание с I — don't."),
                Q("He doesn't ___ coffee.", "drink", "drinks|drinking|drank", "После doesn't — глагол без -s."),
                Q("My dad usually ___ the dishes.", "washes", "washs|wash|washing", "После sh — окончание -es."),
                Q("Water ___ at 100 degrees.", "boils", "is boiling|boil|boiled", "Факт — Present Simple."),
                Q("Where ___ you work?", "do", "does|are|is", "Вопрос с you — do."),
            ]),
        new(
            "there-is-are",
            "There is / there are",
            "A1",
            "Когда сообщаем, что что-то где-то есть, начинаем с there is (один предмет) или there are (несколько): There is a park near my house. There are two cafés on this street. По-русски так говорят «есть», «находится», «имеется».",
            """
            Русское «В комнате стоит диван» по-английски звучит как There is a sofa in the room — то, что есть, идёт после
            there is, а место — в конце.

            there is — с единственным числом и с неисчисляемыми: There is some milk. there are — с множественным:
            There are many people.

            Вопрос: Is there a bank near here? Are there any tickets? Отрицание: There isn't any sugar. There aren't any chairs.

            Если предмет уже известен, there не нужен: The book is on the table (книга известна) — но There is a book
            on the table (сообщаем, что там лежит какая-то книга).
            """,
            [
                Ok("There is a cat in the garden.", "В саду кошка."),
                Ok("There are three bedrooms in the flat.", "В квартире три спальни."),
                No("In the flat are three bedrooms."),
                Ok("Is there a pharmacy near here?", "Здесь рядом есть аптека?"),
            ],
            120,
            SectionBasics,
            [
                Q("There ___ a big tree in our yard.", "is", "are|be|has", "Один предмет — there is."),
                Q("There ___ two windows in the room.", "are", "is|be|have", "Несколько — there are."),
                Q("___ there a bus stop near here?", "Is", "Are|Has|Does", "Вопрос: Is there…? (одна остановка)."),
                Q("There isn't ___ milk in the fridge.", "any", "some|a|many", "В отрицании — any."),
                Q("___ there any questions?", "Are", "Is|Do|Have", "questions — множественное: Are there…?"),
                Q("There ___ some water in the bottle.", "is", "are|be|have", "water неисчисляемое — there is."),
                Q("___ a lot of people in the park today.", "There are", "It is|They are|There is", "Сообщаем, что есть много людей — there are."),
                Q("There ___ any chairs in the kitchen.", "aren't", "isn't|don't|haven't", "chairs — множественное, отрицание: there aren't."),
            ]),
        new(
            "pronouns",
            "Местоимения: I, me, my, mine",
            "A1",
            "I/he/she/we/they — кто делает действие (перед глаголом). me/him/her/us/them — на кого направлено (после глагола и предлога). my/his/her/our/their — «чей» перед существительным, mine/his/hers/ours/theirs — «чей» без существительного.",
            """
            Подлежащее: I, you, he, she, it, we, they — She called me.

            Дополнение (после глагола и предлога): me, you, him, her, it, us, them — Tell him. Come with us.

            Притяжательные перед существительным: my, your, his, her, its, our, their — This is my phone.
            Без существительного: mine, yours, his, hers, ours, theirs — This phone is mine.

            its (его/её — о предмете) пишется без апострофа. it's — это it is.

            Чьё-то: 's — Anna's car, my parents' house (у слова на -s во множественном числе — только апостроф).
            """,
            [
                Ok("She called me yesterday.", "Она звонила мне вчера."),
                No("She called I yesterday."),
                Ok("Is this bag yours?", "Это твоя сумка?"),
                Ok("The dog wagged its tail.", "Собака виляла хвостом."),
                Ok("This is my sister's room.", "Это комната моей сестры."),
            ],
            130,
            SectionBasics,
            [
                Q("Can you help ___?", "me", "I|my|mine", "После глагола — me."),
                Q("___ and Tom are friends.", "Anna", "Her|Him|Anna's", "Кто дружит — подлежащее."),
                Q("This book isn't mine. It's ___.", "hers", "her|she|her's", "Без существительного — hers (без апострофа)."),
                Q("The company changed ___ logo.", "its", "it's|it|their", "its — притяжательное; it's = it is."),
                Q("We invited ___ to the party.", "them", "they|their|theirs", "После глагола — them."),
                Q("Is that ___ car?", "your", "yours|you|you're", "Перед существительным — your."),
                Q("This is ___ house.", "my parents'", "my parent's|my parents|my parentses", "Дом обоих родителей: parents + апостроф."),
                Q("Between you and ___, I don't like him.", "me", "I|my|mine", "После предлога between — me."),
            ]),
        new(
            "plurals",
            "Множественное число",
            "A1",
            "Обычно -s: book → books. После s, x, sh, ch, o — -es: box → boxes, potato → potatoes. Согласная + y → -ies: city → cities. Есть исключения, которые нужно запомнить: man → men, woman → women, child → children, foot → feet, tooth → teeth, mouse → mice, person → people.",
            """
            Правило по окончанию: -s (cars), -es после s, x, z, sh, ch и многих слов на o (buses, watches, tomatoes),
            -ies после согласной + y (baby → babies), но после гласной + y просто -s (day → days).

            -f/-fe часто меняется на -ves: knife → knives, leaf → leaves, life → lives.

            Неправильные формы: men, women, children, feet, teeth, mice, people. Некоторые не меняются: sheep, fish, deer.

            После числа больше одного — всегда множественное: two hours, ten people.
            """,
            [
                Ok("two boxes, three cities, five days"),
                Ok("The children are playing.", "Дети играют."),
                No("The childs are playing."),
                Ok("I brushed my teeth.", "Я почистил зубы."),
            ],
            140,
            SectionBasics,
            [
                Q("There are three ___ in the class.", "children", "childs|childrens|child", "child → children."),
                Q("I bought two ___ of bread.", "loaves", "loafs|loaf|loafes", "f → ves: loaf → loaves."),
                Q("We visited five ___ in Italy.", "cities", "citys|cityes|city", "Согласная + y → ies."),
                Q("Brush your ___ twice a day.", "teeth", "tooths|tooth|teeths", "tooth → teeth."),
                Q("How many ___ came to the meeting?", "people", "persons|peoples|person", "Обычно множественное от person — people."),
                Q("The ___ are in the box.", "toys", "toies|toyes|toy", "Гласная + y → просто -s."),
                Q("Put the ___ on the table.", "knives", "knifes|knife|knivs", "knife → knives."),
                Q("Two ___ are standing at the door.", "women", "womans|womens|woman", "woman → women."),
            ]),
        new(
            "countable-uncountable",
            "Исчисляемые и неисчисляемые: some, any, much, many",
            "A2",
            "Исчисляемое можно посчитать (an apple, two apples), неисчисляемое — нет (water, money, advice, information, news). С неисчисляемыми нет a/an и множественного числа. many — со счётными, much — с неисчисляемыми; a lot of — с любыми. some — в утверждениях и просьбах, any — в вопросах и отрицаниях.",
            """
            Неисчисляемые в английском, хотя по-русски их бывает удобно считать: advice (совет), information,
            news (новость — some news), furniture, luggage, homework, money, bread. Чтобы посчитать: a piece of advice,
            two bottles of water.

            many / much: How many books? How much time? В утвердительных предложениях обычно говорят a lot of:
            I have a lot of work.

            few / little: a few friends (несколько), a little sugar (немного). Без a — «мало»: few people came.

            some — в утверждениях и когда предлагаем или просим: Would you like some tea? any — в вопросах и
            отрицаниях: Do you have any questions? I don't have any money.
            """,
            [
                Ok("Can I give you some advice?", "Можно дать тебе совет?"),
                No("Can I give you an advice?"),
                Ok("How much money do you need?", "Сколько денег тебе нужно?"),
                Ok("There are a few problems.", "Есть несколько проблем."),
                Ok("The news is good.", "Новости хорошие."),
            ],
            150,
            SectionNouns,
            [
                Q("How ___ time do we have?", "much", "many|a lot|few", "time неисчисляемое — much."),
                Q("How ___ people live here?", "many", "much|little|lot", "people исчисляемое — many."),
                Q("She gave me some useful ___.", "advice", "advices|an advice|advise", "advice неисчисляемое — без -s и без an."),
                Q("Do you have ___ brothers?", "any", "some|much|a", "В вопросе — any."),
                Q("Would you like ___ cake?", "some", "any|many|a few", "Предложение (offer) — some."),
                Q("There is ___ sugar left, just a spoon.", "a little", "a few|many|few", "sugar неисчисляемое — a little."),
                Q("I have ___ friends in London, maybe three.", "a few", "a little|much|little", "Исчисляемое — a few."),
                Q("The news ___ really surprising.", "was", "were|are|have been", "news — единственное число: was."),
            ]),
        new(
            "comparatives",
            "Сравнение: bigger, more interesting, the best",
            "A2",
            "Короткие прилагательные: -er и the -est (cheap → cheaper → the cheapest). Длинные (от двух слогов, кроме на -y): more / the most (more expensive, the most expensive). На -y: happy → happier. Исключения: good → better → the best, bad → worse → the worst, far → further.",
            """
            Сравнение двух: than — My flat is smaller than yours. This film is more interesting than the book.

            Превосходная степень — с the: the tallest building, the most beautiful city, the best day.

            Правописание: big → bigger (удвоение), nice → nicer, easy → easier.

            Равенство: as … as — She is as tall as her mother. Not as … as — «не такой, как».

            Нельзя смешивать: «more bigger», «the most cheapest» — ошибки.
            """,
            [
                Ok("This phone is cheaper than that one.", "Этот телефон дешевле того."),
                No("This phone is more cheap than that one."),
                Ok("It's the most expensive hotel in town.", "Это самый дорогой отель в городе."),
                Ok("Today is better than yesterday.", "Сегодня лучше, чем вчера."),
                No("more better"),
            ],
            160,
            SectionAdjectives,
            [
                Q("A car is ___ than a bike.", "faster", "more fast|fastest|the fastest", "Короткое прилагательное: -er."),
                Q("This is ___ book I've ever read.", "the most interesting", "the interestingest|more interesting|most interesting", "Длинное: the most."),
                Q("My English is ___ than last year.", "better", "gooder|more good|best", "good → better."),
                Q("Today is ___ day of the year.", "the hottest", "the hotest|hotter|the most hot", "hot → the hottest (удвоение t)."),
                Q("She is ___ than her sister.", "happier", "more happy|happyer|happiest", "y → ier."),
                Q("The test was ___ than I expected.", "easier", "more easy|easyer|easiest", "easy → easier."),
                Q("He is as tall ___ his father.", "as", "than|like|so", "Равенство: as … as."),
                Q("That was ___ film of the year.", "the worst", "the baddest|worse|the most bad", "bad → worse → the worst."),
            ]),
        new(
            "adverbs-frequency",
            "Наречия: quickly, always, often",
            "A2",
            "Как делается действие — наречие на -ly: quick → quickly, careful → carefully. Исключения: good → well, fast → fast, hard → hard. Наречия частоты (always, usually, often, sometimes, never) ставятся перед смысловым глаголом, но после to be: I always walk. She is always late.",
            """
            Прилагательное описывает предмет (a careful driver), наречие — действие (He drives carefully).

            Правописание: easy → easily, happy → happily; -le → -ly: gentle → gently.

            Неправильные: good → well (She speaks English well), fast → fast, hard → hard (hardly значит «едва»),
            late → late (lately — «в последнее время»).

            Место наречий частоты: перед глаголом — I usually get up at 7; после am/is/are/was — He is never tired;
            между вспомогательным и смысловым — I have always wanted to go there.
            """,
            [
                Ok("She sings beautifully.", "Она красиво поёт."),
                No("She sings beautiful."),
                Ok("He speaks English well.", "Он хорошо говорит по-английски."),
                No("He speaks English good."),
                Ok("I usually walk to work.", "Я обычно хожу на работу пешком."),
                No("I walk usually to work."),
            ],
            170,
            SectionAdjectives,
            [
                Q("Please drive ___.", "carefully", "careful|carefuly|more careful", "Описываем действие — наречие -ly."),
                Q("She plays the piano very ___.", "well", "good|goodly|better", "good → well."),
                Q("He ___ late for work.", "is never", "never is|never|is ever", "После to be: is never."),
                Q("I ___ coffee in the morning.", "usually drink", "drink usually|usually am drink|am usually drink", "Наречие частоты — перед смысловым глаголом."),
                Q("They work very ___.", "hard", "hardly|hardy|harder", "hard — и прилагательное, и наречие; hardly = «едва»."),
                Q("The children played ___.", "happily", "happy|happyly|happilly", "y → i + ly."),
                Q("He runs very ___.", "fast", "fastly|faster|fasting", "fast — без -ly."),
                Q("I have ___ wanted to visit Japan.", "always", "ever|never not|yet", "Между have и смысловым глаголом: have always wanted."),
            ]),
        new(
            "too-enough",
            "Too, enough, so и such",
            "A2",
            "too — «слишком» перед прилагательным: too hot. enough — «достаточно» после прилагательного, но перед существительным: old enough, enough money. so + прилагательное (so nice), such + (a) + прилагательное + существительное (such a nice day).",
            """
            too + прилагательное (+ to do): It's too cold to swim. too much/many + существительное: too much sugar.

            enough: после прилагательного и наречия — She isn't old enough. You didn't run fast enough.
            Перед существительным — We have enough chairs.

            so и such усиливают: so beautiful, so quickly; such a beautiful view, such good friends.
            Часто с that: It was so cold that we stayed at home.

            very — просто «очень», без оттенка «чересчур»: very hot. too hot — «слишком», что-то мешает.
            """,
            [
                Ok("This coffee is too hot to drink.", "Этот кофе слишком горячий, чтобы пить."),
                Ok("He isn't old enough to drive.", "Он недостаточно взрослый, чтобы водить."),
                No("He isn't enough old to drive."),
                Ok("It was such a nice day!", "Был такой хороший день!"),
            ],
            180,
            SectionAdjectives,
            [
                Q("She's not ___ to reach the shelf.", "tall enough", "enough tall|too tall|so tall", "enough — после прилагательного."),
                Q("We don't have ___ for a new car.", "enough money", "money enough|too money|so money", "enough — перед существительным."),
                Q("It's ___ cold to go swimming.", "too", "enough|such|so much", "«Слишком» — too."),
                Q("It was ___ a good film!", "such", "so|too|very", "such a + прилагательное + существительное."),
                Q("The film was ___ boring that I fell asleep.", "so", "such|too|enough", "so + прилагательное + that."),
                Q("There are ___ many people here. Let's go.", "too", "enough|so much|such", "too many — слишком много."),
                Q("They are ___ nice people.", "such", "so|such a|too", "Множественное число — such без a."),
                Q("I ate ___ much cake. I feel sick.", "too", "enough|such|very", "too much — слишком много."),
            ]),
        new(
            "can-could",
            "Can, could, be able to",
            "A2",
            "can — умею, могу сейчас: I can swim. could — умел в прошлом или вежливая просьба: Could you help me? Когда нужна форма, которой у can нет (будущее, perfect, после другого глагола), берите be able to: I'll be able to come. После can/could — глагол без to.",
            """
            Умение: She can speak three languages. В прошлом: I could read when I was four.

            Просьбы и разрешение: Can I sit here? Could you open the window? (could — вежливее). May I…? — ещё формальнее.

            Конкретный успех в прошлом — was able to / managed to: The fire was big, but everyone was able to escape.

            Формы, которых нет у can: will be able to, have been able to, to be able to (I'd like to be able to cook).

            После модальных глаголов — инфинитив без to и без -s: He can drive (не «can to drive», не «cans»).
            """,
            [
                Ok("I can play the guitar.", "Я умею играть на гитаре."),
                No("I can to play the guitar."),
                Ok("Could you repeat that, please?", "Не могли бы вы повторить?"),
                Ok("I'll be able to help you tomorrow.", "Завтра я смогу тебе помочь."),
                No("I will can help you tomorrow."),
            ],
            190,
            SectionModals,
            [
                Q("She ___ speak French.", "can", "cans|can to|is can", "После he/she — can без -s."),
                Q("I ___ swim when I was five.", "could", "can|could to|was can", "Умение в прошлом — could."),
                Q("___ you pass the salt, please?", "Could", "Do|Are|Shall", "Вежливая просьба — Could you…?"),
                Q("Next year I'll ___ drive.", "be able to", "can|could|able", "Будущее — will be able to."),
                Q("He can ___ very fast.", "run", "to run|runs|running", "После can — глагол без to."),
                Q("I'd love to ___ play the piano.", "be able to", "can|could|able", "После to — нужна форма be able to."),
                Q("___ I use your phone?", "Can", "Do|Am|Will", "Просьба разрешения: Can I…?"),
                Q("Despite the rain, we ___ finish the match.", "were able to", "could|can|are able", "Один конкретный успех в прошлом — were able to."),
            ]),
        new(
            "must-should",
            "Must, have to, should",
            "A2",
            "must — «должен» по собственному убеждению или правилу: I must call Mum. have to — обязанность из обстоятельств: I have to work on Saturdays. should — совет: You should see a doctor. mustn't — нельзя, а don't have to — не обязательно.",
            """
            must и have to часто взаимозаменяемы в утверждениях. Но у must нет прошедшего времени: вчера — had to.
            I had to wait for an hour.

            Главная ловушка — отрицание:
            You mustn't smoke here — нельзя, запрещено.
            You don't have to come — не обязательно, можешь не приходить.

            should / shouldn't — совет, мнение: You should sleep more. You shouldn't eat so late. ought to — то же, реже.

            После must, should — глагол без to: You must be careful.
            """,
            [
                Ok("You mustn't park here.", "Здесь нельзя парковаться."),
                Ok("You don't have to pay, it's free.", "Можно не платить, это бесплатно."),
                Ok("I had to get up early yesterday.", "Вчера мне пришлось рано встать."),
                No("I must get up early yesterday."),
                Ok("You should try this cake.", "Тебе стоит попробовать этот торт."),
            ],
            200,
            SectionModals,
            [
                Q("You ___ touch the wires. It's dangerous!", "mustn't", "don't have to|needn't|shouldn't to", "Запрет — mustn't."),
                Q("Tomorrow is Sunday, so I ___ get up early.", "don't have to", "mustn't|haven't to|must not", "Не обязательно — don't have to."),
                Q("Yesterday I ___ work late.", "had to", "must|musted|have to", "Прошлое от must — had to."),
                Q("You look tired. You ___ go to bed.", "should", "must to|have|should to", "Совет — should."),
                Q("Does she ___ wear a uniform?", "have to", "must|has to|should to", "Вопрос с does: have to (без -s)."),
                Q("You ___ eat so much sugar.", "shouldn't", "don't should|not should|mustn't to", "Совет «не стоит» — shouldn't."),
                Q("All passengers ___ wear seat belts.", "must", "must to|should to|has to", "Правило — must, без to."),
                Q("He ___ wear glasses to read.", "has to", "have to|must to|haves to", "he — has to."),
            ]),
        new(
            "questions",
            "Как задать вопрос",
            "A2",
            "Порядок в вопросе: (вопросительное слово) + вспомогательный глагол + подлежащее + смысловой глагол: Where do you live? What did she say? Если спрашиваем о подлежащем (кто? что?), вспомогательный не нужен: Who called you? What happened?",
            """
            Вспомогательный глагол выбирается по времени: do/does (настоящее), did (прошлое), am/is/are (continuous
            и to be), have/has (perfect), will, can и др.

            Where does he work? What are you doing? Have you seen this film? When will they arrive?

            После did глагол в начальной форме: What did you buy? (не «did you bought»).

            Вопрос к подлежащему — прямой порядок: Who lives here? Who broke the window? What makes you happy?

            Предлог часто в конце: Who are you talking to? Where are you from?
            """,
            [
                Ok("Where do you work?", "Где ты работаешь?"),
                No("Where you work?"),
                Ok("What did you say?", "Что ты сказал?"),
                No("What did you said?"),
                Ok("Who told you that?", "Кто тебе это сказал?"),
            ],
            210,
            SectionSentences,
            [
                Q("Where ___ you go last summer?", "did", "do|were|have", "Прошлое время — did."),
                Q("What time ___ the shop open?", "does", "do|is|it", "the shop — 3-е лицо: does."),
                Q("Who ___ this cake? It's delicious!", "made", "did make|did made|does made", "Вопрос к подлежащему — без did."),
                Q("What ___ you doing right now?", "are", "do|is|did", "Сейчас — Present Continuous: are you doing."),
                Q("___ you ever been to Paris?", "Have", "Did|Are|Do", "Опыт — Present Perfect: Have you been."),
                Q("What did she ___?", "say", "said|says|saying", "После did — начальная форма."),
                Q("Who ___ you talking to?", "were", "did|do|was", "Continuous в прошлом: were you talking."),
                Q("How long ___ it take to get there?", "does", "is|do|it", "it — does."),
            ]),
        new(
            "in-on-at",
            "Предлоги времени и места: in, on, at",
            "A1",
            "Время: at — точное время и праздники (at 5 o'clock, at Christmas, at the weekend), on — дни и даты (on Monday, on 5 May), in — месяцы, годы, части суток (in July, in 2020, in the morning). Место: at — точка (at the bus stop), on — поверхность (on the table), in — внутри (in the box, in London).",
            """
            Время от точного к длинному: at 7 pm → on Friday → in March → in 2025 → in the 21st century.

            Исключения: at night, at noon, at the weekend (брит.), on the weekend (амер.). С this, next, last, every
            предлог не нужен: next Monday, last year.

            Место: at home, at work, at school, at the station (как точка встречи); in the kitchen, in a car, in Paris;
            on the wall, on the floor, on a bus/train/plane (общественный транспорт), on the second floor.
            """,
            [
                Ok("The meeting is at 3 pm on Monday.", "Встреча в понедельник в 3 часа дня."),
                Ok("I was born in 1995.", "Я родился в 1995 году."),
                No("I was born at 1995."),
                Ok("She's on the bus.", "Она в автобусе."),
                Ok("See you next week!", "Увидимся на следующей неделе!"),
                No("See you on next week!"),
            ],
            220,
            SectionPrepositions,
            [
                Q("The film starts ___ 8 o'clock.", "at", "in|on|—", "Точное время — at."),
                Q("My birthday is ___ June.", "in", "on|at|—", "Месяц — in."),
                Q("We have English ___ Tuesdays.", "on", "in|at|—", "Дни — on."),
                Q("I'll call you ___ the evening.", "in", "on|at|—", "Часть суток — in the evening (но at night)."),
                Q("She's waiting ___ the bus stop.", "at", "in|on|—", "Точка — at."),
                Q("There's a picture ___ the wall.", "on", "in|at|—", "Поверхность — on."),
                Q("I'll see you ___ next Friday.", "—", "on|at|in", "С next/last/this предлог не нужен."),
                Q("I can't sleep ___ night.", "at", "in|on|—", "Устойчиво: at night."),
            ]),
    ];
}
