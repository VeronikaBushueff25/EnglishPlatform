using EnglishPlatform.Grammar.Domain;

namespace EnglishPlatform.Grammar.Infrastructure.Seed;

/// <summary>Залог, фразовые глаголы, придаточные, условия, косвенная речь, модальные предположения (A2–B2).</summary>
internal static partial class StarterTopics
{
    private static readonly GrammarTopicData[] Advanced =
    [
        new(
            "first-conditional",
            "Условия: реальные (zero и first conditional)",
            "A2",
            "Zero conditional — то, что верно всегда: If you heat ice, it melts (if + Present Simple, Present Simple). First conditional — реальное будущее: If it rains, we'll stay at home (if + Present Simple, will + глагол). После if — без will.",
            """
            Zero: общие истины и правила. If I drink coffee late, I can't sleep. When/if можно менять почти без разницы.

            First: вполне возможная ситуация в будущем. If you study, you'll pass. If she doesn't hurry, she'll miss the bus.

            unless = if not: You won't pass unless you study.

            Части можно менять местами; запятая нужна, когда if стоит первым: We'll stay at home if it rains.

            В главной части могут быть can, may, might, imperative: If you see Tom, tell him to call me.
            """,
            [
                Ok("If you mix red and blue, you get purple.", "Если смешать красный и синий, получится фиолетовый."),
                Ok("If it rains, we'll take a taxi.", "Если пойдёт дождь, возьмём такси."),
                No("If it will rain, we'll take a taxi."),
                Ok("You won't get in unless you have a ticket.", "Без билета не пустят."),
            ],
            500,
            SectionConditionals,
            [
                Q("If you ___ water to 100°C, it boils.", "heat", "will heat|heated|heating", "Zero conditional: Present Simple в обеих частях."),
                Q("If it ___ tomorrow, we'll go to the beach.", "is sunny", "will be sunny|was sunny|be sunny", "После if — настоящее время."),
                Q("If you don't hurry, you ___ the train.", "will miss", "miss|missed|would miss", "Реальное будущее — will."),
                Q("I'll call you if I ___ any news.", "get", "will get|got|getting", "if + Present Simple."),
                Q("___ you study, you won't pass.", "Unless", "If|When|Until", "unless = if not."),
                Q("If you see Anna, ___ her I said hello.", "tell", "you tell|will tell|told", "Повелительное наклонение в главной части."),
                Q("If she ___ the bus, she'll be late.", "misses", "will miss|missed|miss", "she — misses, после if без will."),
                Q("Plants die if they ___ water.", "don't get", "won't get|didn't get|not get", "Zero conditional — общая истина."),
            ]),
        new(
            "passive",
            "Пассивный залог: is made, was built",
            "B1",
            "Пассив — когда важнее, что сделали, а не кто: The bridge was built in 1890. Форма: to be в нужном времени + третья форма (V3). Кто сделал — через by: The book was written by Tolstoy.",
            """
            Время показывает be: is made (Present Simple), was made (Past), has been made (Present Perfect),
            is being made (Continuous), will be made, can be made.

            English is spoken all over the world. My bike was stolen yesterday. The room has been cleaned.
            The road is being repaired.

            by + исполнитель — только если он важен: Hamlet was written by Shakespeare. «Кем-то» не говорят:
            My car was stolen (не «by someone»).

            Вопрос: Where was this photo taken? When will the results be announced?
            """,
            [
                Ok("This house was built in 1920.", "Этот дом построен в 1920 году."),
                No("This house built in 1920."),
                Ok("English is spoken here.", "Здесь говорят по-английски."),
                Ok("The windows are being cleaned.", "Окна сейчас моют."),
            ],
            510,
            SectionVerbs,
            [
                Q("This cheese ___ in France.", "is made", "makes|is making|made", "Пассив, Present Simple: is + V3."),
                Q("The Mona Lisa ___ by Leonardo da Vinci.", "was painted", "painted|is painting|has painted", "Прошлое — was + V3."),
                Q("My wallet ___! I can't find it.", "has been stolen", "has stolen|stole|is stealing", "Результат сейчас — has been + V3."),
                Q("The road ___ at the moment.", "is being repaired", "is repairing|repairs|is repaired now", "Процесс сейчас — is being + V3."),
                Q("The results ___ tomorrow.", "will be announced", "will announce|announce|are announcing", "Будущее — will be + V3."),
                Q("Where ___ this photo taken?", "was", "did|has|is been", "Вопрос в пассиве — was … taken."),
                Q("Spanish ___ in many countries.", "is spoken", "speaks|is speaking|spoken", "Говорят (кто — неважно) — пассив."),
                Q("The letter ___ yet.", "hasn't been sent", "hasn't sent|didn't send|isn't sending", "yet — Present Perfect в пассиве."),
            ]),
        new(
            "phrasal-verbs",
            "Фразовые глаголы",
            "B1",
            "Глагол + частица (up, out, off, on, down…) часто значит совсем другое: give up — бросить, look after — присматривать, turn down — отказать, find out — узнать. Если дополнение — местоимение, оно встаёт между глаголом и частицей: turn it off, pick her up.",
            """
            Смысл обычно не вывести из частей — учите выражение целиком, с примером.

            Самые нужные: get up, wake up, look for (искать), look after (заботиться), look forward to (ждать с
            нетерпением), find out (узнать), give up (бросить), put off (отложить), turn on/off (включить/выключить),
            take off (снять; взлететь), pick up (подобрать, заехать за кем-то), run out of (закончиться), get on with
            (ладить).

            Разделяемые: turn off the light = turn the light off; с местоимением — только turn it off.
            Неразделяемые: look after the kids, look after them (не «look them after»).
            """,
            [
                Ok("I gave up smoking last year.", "Я бросил курить в прошлом году."),
                Ok("Can you turn it off?", "Можешь выключить?"),
                No("Can you turn off it?"),
                Ok("We've run out of milk.", "У нас закончилось молоко."),
            ],
            520,
            SectionVerbs,
            [
                Q("Can you ___ my cat while I'm away?", "look after", "look for|look up|look out", "look after — присматривать."),
                Q("I'm ___ my glasses. Have you seen them?", "looking for", "looking after|looking at|looking up", "look for — искать."),
                Q("We've ___ sugar. Can you buy some?", "run out of", "run off|run over|run into", "run out of — закончиться."),
                Q("It's dark. Turn ___, please.", "the light on", "on it the light|on the light it|it light on", "turn the light on / turn on the light."),
                Q("The music is too loud. Please turn ___.", "it down", "down it|it off down|down", "С местоимением: turn it down."),
                Q("Don't ___! You can do it.", "give up", "give in up|give off|give out", "give up — сдаваться."),
                Q("I'll ___ you ___ at the airport at 6.", "pick … up", "pick … on|take … up|get … up", "pick someone up — заехать за кем-то."),
                Q("I need to ___ what time the train leaves.", "find out", "find up|find off|look out", "find out — узнать."),
            ]),
        new(
            "relative-clauses",
            "Who, which, that, where, whose",
            "B1",
            "Придаточные уточняют, о ком или о чём речь: who — люди, which — предметы, that — и то, и другое (в разговоре), where — место, whose — чей. The woman who lives next door is a doctor. The phone that I bought is great.",
            """
            who / that — о людях: The man who called you is my boss. which / that — о предметах и животных:
            The book which/that you gave me is great.

            where — «где» после места: This is the café where we met. whose — «чей»: That's the girl whose dog bit me.

            Если who/which/that — дополнение (после него идёт своё подлежащее), его можно опустить:
            The film (that) we watched was boring. Но не если это подлежащее: The man who lives here (who не убрать).

            Уточнение через запятую (дополнительная информация) — без that: My brother, who lives in Paris, is a chef.
            """,
            [
                Ok("The man who fixed my car was very friendly.", "Мужчина, который починил мою машину, был очень приветлив."),
                Ok("This is the house where I grew up.", "Это дом, где я вырос."),
                Ok("The cake (that) you made was delicious.", "Торт, который ты испёк, был вкусный."),
                No("My mother, that lives in Omsk, is a teacher."),
            ],
            530,
            SectionSentences,
            [
                Q("The girl ___ sits next to me is from Spain.", "who", "which|where|whose", "О человеке — who."),
                Q("I lost the watch ___ my dad gave me.", "that", "who|where|whose", "О предмете — that/which."),
                Q("This is the town ___ I was born.", "where", "which|who|that", "Место — where."),
                Q("That's the man ___ car was stolen.", "whose", "who|who's|which", "Чей — whose."),
                Q("Paris, ___ is the capital of France, is beautiful.", "which", "that|where|what", "Через запятую — which, не that."),
                Q("The people ___ we met were friendly.", "—", "what|where|whose", "who/that — дополнение, можно опустить."),
                Q("Do you know anyone ___ speaks Chinese?", "who", "which|whose|where", "anyone — человек: who."),
                Q("The film ___ won the Oscar was boring.", "that", "who|what|where", "О фильме — that/which."),
            ]),
        new(
            "modal-deduction",
            "Must be, might be, can't be: предположения",
            "B2",
            "Насколько мы уверены: must — почти уверен, что да (He must be tired — он ведь работал 12 часов), might/may/could — возможно (She might be at home), can't — уверен, что нет (It can't be true). О прошлом — с have + V3: She must have forgotten.",
            """
            Настоящее: must / might / may / could / can't + глагол: The lights are off. They must be out.
            Who's at the door? — It might be the postman. That can't be Tom — he's in London.

            Процесс сейчас: must be + -ing — He must be working.

            Прошлое: must have done, might have done, can't/couldn't have done: I can't find my keys. I must have left
            them at work. She didn't answer — she might have been asleep. He can't have seen us.

            Противоположность must в этом значении — can't, а не mustn't (mustn't — запрет).
            """,
            [
                Ok("You've been travelling all day. You must be exhausted.", "Ты весь день в дороге — наверняка вымотался."),
                Ok("She isn't answering. She might be busy.", "Она не отвечает. Может быть, занята."),
                Ok("That can't be right.", "Не может быть, чтобы это было правильно."),
                No("That mustn't be right."),
                Ok("I must have left my phone in the taxi.", "Наверное, я оставил телефон в такси."),
            ],
            540,
            SectionModals,
            [
                Q("He's been running for an hour. He ___ be tired.", "must", "can't|mustn't|should", "Почти уверены — must."),
                Q("That ___ be Anna. She's on holiday in Spain.", "can't", "mustn't|must|should", "Уверены, что нет — can't."),
                Q("I'm not sure where Tom is. He ___ be in the garden.", "might", "must|can't|should to", "Возможно — might."),
                Q("The ground is wet. It ___ rained last night.", "must have", "must|can't have|should", "Вывод о прошлом — must have + V3."),
                Q("She ___ have seen us — she didn't say hello.", "can't", "mustn't|must|should", "Уверены, что не видела — can't have."),
                Q("I can't find my keys. I ___ have left them at work.", "may", "must not|can't|should", "Возможно, в прошлом — may/might have."),
                Q("He isn't answering. He ___ be driving.", "might", "can|mustn't|shouldn't to", "Возможно, процесс сейчас — might be driving."),
                Q("They ___ have got lost — they have a GPS.", "can't", "must|mustn't|should", "Уверены, что нет — can't have."),
            ]),
        new(
            "wishes",
            "I wish и if only: сожаления",
            "B2",
            "Жаль, что сейчас не так: wish + прошедшее время — I wish I had more time (у меня мало времени). Жаль, что в прошлом было так: wish + had + V3 — I wish I hadn't said that. Недовольство чужим поведением: wish + would — I wish you would stop talking.",
            """
            О настоящем — на ступень назад: I wish I knew the answer. I wish I were taller (were — для всех лиц,
            was в разговоре).

            О прошлом — Past Perfect: I wish I had studied harder at school. If only I hadn't missed the train!

            would — о том, что раздражает и что другой мог бы изменить: I wish it would stop raining. I wish he would
            call me. О себе would не используют: не «I wish I would».

            If only — то же, но эмоциональнее.
            """,
            [
                Ok("I wish I could speak French.", "Жаль, что я не говорю по-французски."),
                Ok("I wish I hadn't eaten so much.", "Зря я столько съел."),
                Ok("I wish you would listen to me.", "Ну послушай же меня."),
                No("I wish I would have more money."),
            ],
            550,
            SectionConditionals,
            [
                Q("I wish I ___ a car. I have to walk everywhere.", "had", "have|would have|have had", "О настоящем — прошедшее время."),
                Q("I wish I ___ to the party yesterday.", "had gone", "went|would go|have gone", "О прошлом — had + V3."),
                Q("I wish you ___ making that noise!", "would stop", "stopped|had stopped|stop", "Раздражение — would."),
                Q("I wish I ___ taller.", "were", "am|would be|have been", "wish + were."),
                Q("If only I ___ the answer!", "knew", "know|had know|would know", "О настоящем — knew."),
                Q("She wishes she ___ that dress. It was a waste of money.", "hadn't bought", "didn't buy|wouldn't buy|hasn't bought", "Сожаление о прошлом — hadn't + V3."),
                Q("I wish I ___ speak Japanese.", "could", "can|would|will", "Умение сейчас — could."),
                Q("I wish it ___ raining. I want to go out.", "would stop", "stops|stopped already|has stopped", "Хотим, чтобы изменилось, — would."),
            ]),
        new(
            "reported-speech",
            "Косвенная речь: he said that…",
            "B2",
            "Пересказывая чужие слова, время обычно сдвигается на шаг назад: «I'm tired» → She said (that) she was tired. «I will call» → He said he would call. В вопросах — прямой порядок слов и if/whether: She asked where I lived. He asked if I was OK.",
            """
            Сдвиг времён: am/is → was, do → did, did/have done → had done, will → would, can → could.
            «I've lost my key» → He said he had lost his key.

            Меняются местоимения и указатели: today → that day, tomorrow → the next day, here → there.

            say и tell: say (that)… — He said he was busy; tell + кому — He told me he was busy (не «said me»).

            Вопросы: порядок как в утверждении, без do/did: «Where do you work?» → She asked me where I worked.
            «Are you OK?» → He asked if I was OK.

            Просьбы и приказы: tell/ask + to: She asked me to close the door. He told me not to worry.

            Если сказанное верно до сих пор, сдвиг не обязателен: He said he lives in Moscow.
            """,
            [
                Ok("She said she was tired.", "Она сказала, что устала."),
                Ok("He told me he would help.", "Он сказал мне, что поможет."),
                No("He said me he would help."),
                Ok("She asked where I lived.", "Она спросила, где я живу."),
                No("She asked where did I live."),
            ],
            560,
            SectionConditionals,
            [
                Q("«I'm hungry,» he said. → He said he ___ hungry.", "was", "is|has been|be", "is → was."),
                Q("«I will come,» she said. → She said she ___ come.", "would", "will|can|has", "will → would."),
                Q("He ___ me that he was busy.", "told", "said|asked|spoke", "tell + кому: told me."),
                Q("She asked me where I ___.", "worked", "did work|do work|work did", "Вопрос в косвенной речи — прямой порядок."),
                Q("He asked ___ I liked coffee.", "if", "that|do|what", "Вопрос «да/нет» — if/whether."),
                Q("«I've lost my phone,» she said. → She said she ___ her phone.", "had lost", "has lost|lost|loses", "have lost → had lost."),
                Q("The teacher told us ___ late.", "not to be", "don't be|not be|to not being", "Приказ в отрицании: told us not to…"),
                Q("«Can you swim?» he asked. → He asked if I ___ swim.", "could", "can|could to|was can", "can → could."),
            ]),
    ];
}
