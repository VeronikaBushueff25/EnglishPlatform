using EnglishPlatform.Pets.Domain;
using Shouldly;

namespace EnglishPlatform.Pets.Tests;

/// <summary>Каталог питомцев из админки: правки поверх встроенного, проверки, смена зверька.</summary>
public sealed class PetCatalogTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 3);

    private static PetPaletteDef Mint() => new("mint", "Мятный", PetCatalog.ColorKeys.ToDictionary(k => k, _ => "#7FD8BE"));

    private static PetCatalog With(
        Func<IReadOnlyList<PetPaletteDef>, IReadOnlyList<PetPaletteDef>>? hamster = null,
        IReadOnlyList<PetAccessoryDef>? accessories = null,
        IReadOnlyList<PetDecorDef>? decor = null)
    {
        var palettes = PetCatalog.Default.Palettes.ToDictionary(p => p.Key, p => p.Value);
        if (hamster is not null)
        {
            palettes[PetSpecies.Hamster] = hamster(palettes[PetSpecies.Hamster]);
        }

        return new PetCatalog(palettes, accessories ?? PetCatalog.Default.Accessories, decor ?? PetCatalog.Default.Decor);
    }

    [Fact]
    public void Built_in_catalog_is_valid()
    {
        PetCatalog.Default.Problems().ShouldBeEmpty();
        PetCatalog.Merge(null).ShouldBeSameAs(PetCatalog.Default);
    }

    [Fact]
    public void Merge_keeps_admin_edits_and_adds_what_appeared_in_code()
    {
        var stored = new PetCatalog(
            new Dictionary<PetSpecies, IReadOnlyList<PetPaletteDef>> { [PetSpecies.Hamster] = [Mint()] },
            [new PetAccessoryDef("bow", "Бант", 9), new PetAccessoryDef("cape", "Плащ", 1)],
            [new PetDecorDef("rug", "Ковёр", DecorCounter.Lessons, 2, Enabled: false)]);

        PetCatalog merged = PetCatalog.Merge(stored);

        merged.Palettes[PetSpecies.Hamster].Select(p => p.Key).ShouldBe(["mint", "golden", "white", "gray", "chocolate", "panda"]);
        merged.Palettes[PetSpecies.Cat].Count.ShouldBe(6);
        merged.Accessories.Single(a => a.Key == "bow").Level.ShouldBe(9);
        merged.Accessories.ShouldNotContain(a => a.Key == "cape"); // рисунка нет
        merged.Accessories.Count.ShouldBe(PetCatalog.Default.Accessories.Count);
        merged.Decor.Single(d => d.Key == "rug").Enabled.ShouldBeFalse();
        merged.EnabledDecor.ShouldNotContain(d => d.Key == "rug");
    }

    [Fact]
    public void Problems_catch_bad_colors_duplicates_removed_built_ins_and_unknown_things()
    {
        With(h => [.. h, Mint()]).Problems().ShouldBeEmpty();
        With(h => [.. h, Mint() with { Colors = new Dictionary<string, string> { ["fur"] = "red" } }]).Problems().ShouldNotBeEmpty();
        With(h => [.. h, Mint() with { Key = "Мята" }]).Problems().ShouldNotBeEmpty();
        With(h => [.. h, Mint(), Mint()]).Problems().ShouldContain(p => p.Contains("дважды"));
        With(h => h.Skip(1).ToList()).Problems().ShouldContain(p => p.Contains("не удалить"));
        With(h => h.Select(p => p with { Enabled = false }).ToList()).Problems().ShouldContain(p => p.Contains("включённый"));
        With(accessories: [new PetAccessoryDef("cape", "Плащ", 1)]).Problems().ShouldNotBeEmpty();
        With(decor: [new PetDecorDef("rug", "Коврик", DecorCounter.Lessons, -1)]).Problems().ShouldNotBeEmpty();
    }

    [Fact]
    public void Admin_settings_decide_what_can_be_chosen_and_worn()
    {
        PetCatalog catalog = With(
            h => [.. h.Select(p => p.Key == "white" ? p with { Enabled = false } : p), Mint()],
            accessories: PetCatalog.Default.Accessories.Select(a => a.Key == "bow" ? a with { Level = 1 } : a with { Enabled = a.Key != "scarf" }).ToList());

        catalog.IsKnownPalette(PetSpecies.Hamster, "mint").ShouldBeTrue();
        catalog.IsKnownPalette(PetSpecies.Hamster, "white").ShouldBeFalse();
        catalog.FirstPalette(PetSpecies.Hamster).ShouldBe("golden");

        Pet pet = Pet.Adopt(Guid.NewGuid(), PetSpecies.Hamster, "white", "Хома", Start);
        pet.Restyle("white", catalog).ShouldBeTrue(); // свой выключенный окрас оставить можно
        pet.Restyle("mint", catalog).ShouldBeTrue();
        pet.Restyle("white", catalog).ShouldBeFalse(); // а вернуться к нему — уже нет

        pet.Wear("bow", catalog: catalog).ShouldBeTrue(); // в админке бантик с первого уровня
        pet.OnLessonFinished(60, 60, false, Today, Start);
        pet.OnLessonFinished(60, 60, false, Today, Start);
        pet.Level.ShouldBeGreaterThanOrEqualTo(3);
        pet.AccessoriesFor(PetPerks.None, catalog).ShouldNotContain("scarf"); // выключен
    }

    [Fact]
    public void Changing_species_keeps_progress()
    {
        Pet pet = Pet.Adopt(Guid.NewGuid(), PetSpecies.Cat, "ginger", "Пушок", Start);
        pet.OnLessonFinished(20, 20, false, Today, Start);
        int xp = pet.Xp;
        int treats = pet.Treats;

        pet.ChangeSpecies(PetSpecies.Corgi, "ginger").ShouldBeFalse(); // у корги нет такого окраса
        pet.Species.ShouldBe(PetSpecies.Cat);

        pet.ChangeSpecies(PetSpecies.Hamster, "chocolate").ShouldBeTrue();
        pet.Species.ShouldBe(PetSpecies.Hamster);
        pet.Palette.ShouldBe("chocolate");
        pet.Xp.ShouldBe(xp);
        pet.Treats.ShouldBe(treats);
        pet.LessonsCompleted.ShouldBe(1);
        pet.Name.ShouldBe("Пушок");
    }
}
