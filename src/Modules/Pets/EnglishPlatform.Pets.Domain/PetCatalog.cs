using System.Text.RegularExpressions;

namespace EnglishPlatform.Pets.Domain;

/// <summary>
/// Окрас: название и цвета частей рисунка (fur — шерсть, shade — тень шерсти, belly — живот и мордочка, stripe — полоски
/// и пятна, inner — уши внутри и лапки, nose — нос, eye — радужка, pupil — зрачок, line — контур).
/// </summary>
public sealed record PetPaletteDef(string Key, string Label, IReadOnlyDictionary<string, string> Colors, bool Enabled = true, bool Plus = false);

/// <summary>Аксессуар: с какого уровня открывается. Рисунок — на клиенте, поэтому набор ключей фиксирован.</summary>
public sealed record PetAccessoryDef(string Key, string Label, int Level, bool Enabled = true);

/// <summary>Вещь в комнате — достижение: что считать и сколько нужно. Рисунок — на клиенте, ключи фиксированы.</summary>
public sealed record PetDecorDef(string Key, string Label, DecorCounter Counter, int Target, bool Enabled = true);

/// <summary>
/// Каталог питомцев: окрасы, аксессуары, обстановка. Значения по умолчанию — здесь; администратор меняет названия,
/// уровни, пороги, включает и выключает, добавляет новые окрасы (цвета). Новые виды зверей, аксессуары и мебель —
/// это новые рисунки, они добавляются в код.
/// </summary>
public sealed partial record PetCatalog(
    IReadOnlyDictionary<PetSpecies, IReadOnlyList<PetPaletteDef>> Palettes,
    IReadOnlyList<PetAccessoryDef> Accessories,
    IReadOnlyList<PetDecorDef> Decor)
{
    /// <summary>Части рисунка, у которых есть цвет.</summary>
    public static readonly string[] ColorKeys = ["fur", "shade", "belly", "stripe", "inner", "nose", "eye", "pupil", "line"];

    public const int MaxLabelLength = 32;
    public const int MaxLevel = 50;
    public const int MaxTarget = 100_000;

    private static Dictionary<string, string> C(string fur, string shade, string belly, string stripe, string inner, string nose, string eye, string pupil, string line) =>
        new() { ["fur"] = fur, ["shade"] = shade, ["belly"] = belly, ["stripe"] = stripe, ["inner"] = inner, ["nose"] = nose, ["eye"] = eye, ["pupil"] = pupil, ["line"] = line };

    public static readonly PetCatalog Default = new(
        new Dictionary<PetSpecies, IReadOnlyList<PetPaletteDef>>
        {
            [PetSpecies.Cat] =
            [
                new("ginger", "Рыжий", C("#F2A65A", "#DC8636", "#FFF1DF", "#D47A2C", "#F6B3AA", "#EE8A8A", "#2E2433", "#2E2433", "#8A4F1F")),
                new("gray", "Серый", C("#A9B3C1", "#8893A4", "#F1F3F7", "#8A95A6", "#F2B8B5", "#E98C93", "#2E2433", "#2E2433", "#5C6676")),
                new("black", "Чёрный", C("#3D3B4A", "#2C2A37", "#575566", "transparent", "#B9868B", "#D98A98", "#F0C64E", "#1C1B22", "#1C1B22")),
                new("white", "Белый", C("#FBF8F3", "#E7E0D6", "#FFFFFF", "transparent", "#F6BDB8", "#F09AA0", "#5BA8D9", "#24303B", "#B8AC9C")),
                new("tabby", "Полосатый", C("#B8916A", "#9C764F", "#F4E9DC", "#6E5137", "#EDB2A6", "#D98478", "#3A5B2B", "#1F2A19", "#5B4129")),
                new("galaxy", "Космический", C("#5B4BB7", "#45389A", "#C9C2F5", "#F5D76E", "#E7A6D8", "#F29AC8", "#7FE3E0", "#1D1838", "#2A2160"), Plus: true),
            ],
            [PetSpecies.Corgi] =
            [
                new("red", "Рыжий", C("#E8914A", "#CC742F", "#FFF8F0", "#E8914A", "#F4B8A0", "#2C2530", "#2C2530", "#2C2530", "#8E4E1C")),
                new("fawn", "Песочный", C("#E9BA79", "#D29C55", "#FFF9F0", "#E9BA79", "#F4C4AE", "#2C2530", "#2C2530", "#2C2530", "#94683A")),
                new("tricolor", "Триколор", C("#3B3541", "#2A2530", "#FFF8F0", "#D78F4B", "#C99A8E", "#1E1A22", "#2C2530", "#2C2530", "#1E1A22")),
                new("merle", "Голубой мерль", C("#9AA9BF", "#7D8CA4", "#FFFFFF", "#4A5468", "#E7B3B5", "#2C2530", "#5BA8D9", "#1E2430", "#4A5468"), Plus: true),
            ],
            [PetSpecies.Hamster] =
            [
                new("golden", "Золотистый", C("#E8AB62", "#D08F45", "#FFF3E1", "#E8AB62", "#F4B3AE", "#EE8F98", "#2B2230", "#2B2230", "#93622B")),
                new("white", "Белый", C("#FBF7F1", "#E6DDD1", "#FFFFFF", "#FBF7F1", "#F5BABA", "#F09AA3", "#8E2F45", "#5E1B2C", "#B6A897")),
                new("gray", "Серый", C("#9FA5B1", "#838A98", "#EEF0F4", "#9FA5B1", "#EDB4B6", "#E58F9A", "#2B2230", "#2B2230", "#5A606D")),
                new("chocolate", "Шоколадный", C("#8C5F42", "#734B32", "#F2E2D2", "#8C5F42", "#D9A39C", "#D98390", "#1F181C", "#1F181C", "#4A2F1F")),
                new("panda", "Панда", C("#FFFFFF", "#E4E4EA", "#FFFFFF", "#2E2B36", "#F2B8C0", "#2E2B36", "#2E2B36", "#2E2B36", "#2E2B36"), Plus: true),
            ],
        },
        [
            new("bow", "Бантик", 2),
            new("scarf", "Шарф", 3),
            new("glasses", "Очки", 4),
            new("hat", "Колпачок", 5),
            new("crown", "Корона", 7),
        ],
        [
            new("rug", "Коврик", DecorCounter.Lessons, 0),
            new("plant", "Цветок", DecorCounter.Lessons, 1),
            new("lamp", "Торшер", DecorCounter.Lessons, 5),
            new("books", "Книжная полка", DecorCounter.WordsAdded, 20),
            new("globe", "Глобус", DecorCounter.BestStreak, 3),
            new("armchair", "Кресло для чтения", DecorCounter.TextsRead, 3),
            new("poster", "Постер «Hello!»", DecorCounter.QuestsCompleted, 10),
            new("fishbowl", "Аквариум", DecorCounter.QuizCorrect, 30),
            new("bed", "Лежанка", DecorCounter.BestStreak, 7),
            new("lights", "Гирлянда", DecorCounter.GamesPlayed, 15),
            new("trophy", "Кубок", DecorCounter.Lessons, 30),
        ]);

    public bool IsKnownPalette(PetSpecies species, string palette, bool enabledOnly = true) =>
        Palettes.TryGetValue(species, out IReadOnlyList<PetPaletteDef>? list) && list.Any(p => p.Key == palette && (p.Enabled || !enabledOnly));

    /// <summary>Окрас только для Plus.</summary>
    public bool IsPlusPalette(PetSpecies species, string palette) =>
        Palettes.TryGetValue(species, out IReadOnlyList<PetPaletteDef>? list) && list.Any(p => p.Key == palette && p.Plus);

    /// <summary>Первый включённый окрас вида — при смене вида, если окрас не выбран.</summary>
    public string FirstPalette(PetSpecies species) => Palettes[species].FirstOrDefault(p => p.Enabled && !p.Plus)?.Key ?? Palettes[species][0].Key;

    public IReadOnlyList<string> AccessoriesFor(int level) =>
        Accessories.Where(a => a.Enabled && level >= a.Level).Select(a => a.Key).ToList();

    public IEnumerable<PetDecorDef> EnabledDecor => Decor.Where(d => d.Enabled);

    /// <summary>
    /// Сохранённый каталог поверх значений по умолчанию: правки и новые окрасы — из сохранённого; аксессуары, вещи
    /// и встроенные окрасы, которых в сохранённом ещё нет (появились в новой версии), — по умолчанию.
    /// Неизвестные ключи аксессуаров и вещей отбрасываются — для них нет рисунка.
    /// </summary>
    public static PetCatalog Merge(PetCatalog? stored)
    {
        if (stored is null)
        {
            return Default;
        }

        var palettes = new Dictionary<PetSpecies, IReadOnlyList<PetPaletteDef>>();
        foreach ((PetSpecies species, IReadOnlyList<PetPaletteDef> defaults) in Default.Palettes)
        {
            // Встроенный окрас Plus остаётся окрасом Plus, даже если в сохранённой правке флага нет.
            List<PetPaletteDef> own = stored.Palettes.TryGetValue(species, out IReadOnlyList<PetPaletteDef>? list)
                ? list.Select(p => defaults.FirstOrDefault(d => d.Key == p.Key) is { Plus: true } ? p with { Plus = true } : p).ToList()
                : [];
            own.AddRange(defaults.Where(d => own.All(o => o.Key != d.Key)));
            palettes[species] = own;
        }

        List<PetAccessoryDef> accessories = Default.Accessories
            .Select(d => stored.Accessories.FirstOrDefault(a => a.Key == d.Key) ?? d)
            .ToList();
        List<PetDecorDef> decor = Default.Decor
            .Select(d => stored.Decor.FirstOrDefault(x => x.Key == d.Key) ?? d)
            .ToList();
        return new PetCatalog(palettes, accessories, decor);
    }

    public static bool IsBuiltInPalette(PetSpecies species, string key) => Default.Palettes[species].Any(p => p.Key == key);

    /// <summary>Ошибки каталога от администратора (по-русски); пусто — можно сохранять.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        foreach ((PetSpecies species, IReadOnlyList<PetPaletteDef> list) in Palettes)
        {
            if (!list.Any(p => p.Enabled))
            {
                problems.Add($"{species}: нужен хотя бы один включённый окрас");
            }

            if (!list.Any(p => p.Enabled && !p.Plus))
            {
                problems.Add($"{species}: нужен хотя бы один включённый окрас без Plus");
            }

            foreach (PetPaletteDef p in list)
            {
                if (!PaletteKey().IsMatch(p.Key))
                {
                    problems.Add($"{species}: ключ окраса «{p.Key}» — латиница, цифры и дефис, 2–16 символов");
                }

                if (string.IsNullOrWhiteSpace(p.Label) || p.Label.Length > MaxLabelLength)
                {
                    problems.Add($"{species}/{p.Key}: название от 1 до {MaxLabelLength} символов");
                }

                foreach (string key in ColorKeys)
                {
                    if (!p.Colors.TryGetValue(key, out string? color) || !(color == "transparent" || Color().IsMatch(color)))
                    {
                        problems.Add($"{species}/{p.Key}: цвет «{key}» — в виде #RRGGBB или transparent");
                    }
                }
            }

            foreach (string dup in list.GroupBy(p => p.Key).Where(g => g.Count() > 1).Select(g => g.Key))
            {
                problems.Add($"{species}: окрас «{dup}» встречается дважды");
            }

            foreach (PetPaletteDef builtIn in Default.Palettes[species].Where(d => list.All(p => p.Key != d.Key)))
            {
                problems.Add($"{species}: встроенный окрас «{builtIn.Key}» можно выключить, но не удалить");
            }
        }

        foreach (PetAccessoryDef a in Accessories)
        {
            if (Default.Accessories.All(d => d.Key != a.Key))
            {
                problems.Add($"Аксессуара «{a.Key}» нет в рисунках");
            }

            if (a.Level is < 1 or > MaxLevel || string.IsNullOrWhiteSpace(a.Label) || a.Label.Length > MaxLabelLength)
            {
                problems.Add($"Аксессуар «{a.Key}»: уровень 1–{MaxLevel} и название до {MaxLabelLength} символов");
            }
        }

        foreach (PetDecorDef d in Decor)
        {
            if (Default.Decor.All(x => x.Key != d.Key))
            {
                problems.Add($"Вещи «{d.Key}» нет в рисунках комнаты");
            }

            if (d.Target is < 0 or > MaxTarget || string.IsNullOrWhiteSpace(d.Label) || d.Label.Length > MaxLabelLength)
            {
                problems.Add($"Вещь «{d.Key}»: порог 0–{MaxTarget} и название до {MaxLabelLength} символов");
            }
        }

        return problems;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,15}$")]
    private static partial Regex PaletteKey();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Color();
}

/// <summary>Сохранённые правки каталога (одна запись).</summary>
public sealed class PetCatalogRecord
{
    public const int SingleId = 1;

    public int Id { get; set; }

    public string Json { get; set; } = "";

    public DateTimeOffset UpdatedAt { get; set; }
}
