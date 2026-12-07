using EnglishPlatform.Grammar.Domain;

namespace EnglishPlatform.Grammar.Infrastructure.Seed;

/// <summary>Разделы и упражнения для шести первых тем. В упражнении первый вариант — верный.</summary>
internal static partial class StarterTopics
{
    public const string SectionBasics = "Основы";
    public const string SectionTenses = "Времена";
    public const string SectionFuture = "Будущее время";
    public const string SectionModals = "Модальные глаголы";
    public const string SectionNouns = "Существительные и артикли";
    public const string SectionAdjectives = "Прилагательные и наречия";
    public const string SectionVerbs = "Глагол и его формы";
    public const string SectionSentences = "Вопросы и сложные предложения";
    public const string SectionPrepositions = "Предлоги";
    public const string SectionConditionals = "Условия и косвенная речь";
    public const string SectionSpelling = "Правописание";

    private static readonly Dictionary<string, string> CoreSections = new()
    {
        ["articles"] = SectionNouns,
        ["word-forms"] = SectionVerbs,
        ["spelling"] = SectionSpelling,
        ["prepositions"] = SectionPrepositions,
        ["gerund-infinitive"] = SectionVerbs,
        ["conditionals"] = SectionConditionals,
    };

    private static readonly Dictionary<string, IReadOnlyList<GrammarExercise>> CoreExercises = new()
    {
        ["articles"] =
        [
            Q("I saw ___ elephant at the zoo.", "an", "a|the|—", "elephant начинается с гласного звука, впервые упоминается — an."),
            Q("Can you close ___ door, please?", "the", "a|an|—", "Понятно, какая дверь — та, что здесь. Поэтому the."),
            Q("She wants to be ___ doctor.", "a", "the|an|—", "Профессия: a doctor, an engineer."),
            Q("We need ___ advice.", "—", "an|a|the", "advice — неисчисляемое, a/an с ним не бывает."),
            Q("It takes ___ hour to get there.", "an", "a|the|—", "В hour h не читается — первый звук гласный, значит an."),
            Q("___ sun rises in the east.", "The", "A|An|—", "Солнце одно — the sun."),
            Q("He goes to ___ university in Leeds.", "a", "an|the|—", "university начинается со звука «ю» (согласный) — a."),
            Q("I like ___ music, especially jazz.", "—", "a|the|an", "О музыке вообще — без артикля."),
        ],
        ["word-forms"] =
        [
            Q("She ___ in a bank.", "works", "work|working|worked", "she — 3-е лицо, настоящее время: -s."),
            Q("Yesterday he ___ the offer.", "refused", "refuse|refuses|refusing", "Yesterday — прошедшее время: -ed."),
            Q("They are ___ dinner now.", "having", "have|has|had", "После am/is/are — форма -ing."),
            Q("I have two ___.", "boxes", "boxs|box|boxies", "После x — окончание -es."),
            Q("He ___ to London last year.", "went", "goed|go|gone", "go — неправильный глагол: go → went → gone."),
            Q("My brother ___ football every weekend.", "plays", "play|plaies|playing", "he — -s; после гласной y не меняется: plays."),
            Q("She ___ English for two years.", "studied", "studyed|studies|study", "y после согласной → i: study → studied."),
            Q("There are three ___ in the street.", "cities", "citys|city|cityes", "y после согласной → ies: city → cities."),
        ],
        ["spelling"] =
        [
            Q("We ___ the car near the station.", "stopped", "stoped|stopt|stopping", "Короткий глагол с одной гласной: согласная удваивается — stopped."),
            Q("Her flat is ___ than mine.", "bigger", "biger|more big|bigest", "big → bigger: удваиваем g."),
            Q("I'm ___ a trip to Spain.", "planning", "planing|planeing|plannig", "plan → planning."),
            Q("Can you give me some ___?", "advice", "advise|advices|advize", "Существительное — advice, глагол — advise."),
            Q("Don't ___ your keys again!", "lose", "loose|loos|lost", "lose — терять; loose — свободный, незатянутый."),
            Q("They left ___ bags in the car.", "their", "there|they're|theyr", "their — их; there — там; they're = they are."),
            Q("We need to protect the ___.", "environment", "enviroment|enviromment|envirnment", "environment — не забудьте n перед m."),
            Q("Is it ___ to book a table?", "necessary", "neccessary|necesary|neccesary", "necessary: одна c, две s."),
        ],
        ["prepositions"] =
        [
            Q("It depends ___ the price.", "on", "of|from|at", "depend on — зависеть от."),
            Q("She's very good ___ maths.", "at", "in|on|with", "good at — хорош в чём-то."),
            Q("Are you interested ___ history?", "in", "at|for|about", "interested in."),
            Q("He's afraid ___ dogs.", "of", "from|before|at", "afraid of."),
            Q("Who is responsible ___ this project?", "for", "of|on|about", "responsible for."),
            Q("I'm looking forward ___ the holidays.", "to", "for|at|on", "look forward to."),
            Q("We have to deal ___ this problem.", "with", "about|on|for", "deal with — разбираться с чем-то."),
            Q("She applied ___ a new job.", "for", "to|on|at", "apply for a job; apply to a company."),
        ],
        ["gerund-infinitive"] =
        [
            Q("I enjoy ___ in the morning.", "running", "to run|run|ran", "После enjoy — -ing."),
            Q("We decided ___ a taxi.", "to take", "taking|take|took", "После decide — to + глагол."),
            Q("Would you mind ___ the window?", "opening", "to open|open|opened", "После mind — -ing."),
            Q("She refused ___ the question.", "to answer", "answering|answer|answered", "После refuse — to."),
            Q("He keeps ___ the same mistake.", "making", "to make|make|made", "keep doing — продолжать делать."),
            Q("I'm used to ___ early.", "getting up", "get up|got up|gets up", "be used to — здесь to предлог, после него -ing."),
            Q("They managed ___ the last train.", "to catch", "catching|catch|caught", "После manage — to."),
            Q("Have you finished ___ the report?", "writing", "to write|write|wrote", "После finish — -ing."),
        ],
        ["conditionals"] =
        [
            Q("If I ___ rich, I would buy a boat.", "were", "would be|am|will be", "Second conditional: в части с if — прошедшее (were), без would."),
            Q("If she had studied, she ___ the exam.", "would have passed", "would pass|passed|will pass", "Third conditional: would have + V3."),
            Q("If I ___ you, I'd apologise.", "were", "was being|am|would be", "If I were you — устойчивая форма совета."),
            Q("We would have come if you ___ us.", "had invited", "invited|would invite|have invited", "Прошлое, которого не было: had + V3."),
            Q("If he ___ more, he would be healthier.", "exercised", "would exercise|exercises|will exercise", "Воображаемое настоящее: прошедшее время после if."),
            Q("If they had left earlier, they ___ the plane.", "wouldn't have missed", "didn't miss|wouldn't miss|won't miss", "Третий тип: would have + V3."),
            Q("What would you do if you ___ the lottery?", "won", "would win|win|had won", "Второй тип — won, без would."),
            Q("If I had known, I ___ you.", "would have told", "would tell|told|will tell", "Сожаление о прошлом — would have + V3."),
        ],
    };
}
