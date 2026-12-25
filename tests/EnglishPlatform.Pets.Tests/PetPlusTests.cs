using EnglishPlatform.Pets.Domain;
using Shouldly;

namespace EnglishPlatform.Pets.Tests;

public sealed class PetPlusTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private static Pet NewPet() => Pet.Adopt(Guid.NewGuid(), PetSpecies.Cat, "ginger", "Пушок", Start);

    [Fact]
    public void Plus_palette_needs_plus()
    {
        Pet pet = NewPet();

        pet.Restyle("galaxy").ShouldBeFalse();
        pet.Palette.ShouldBe("ginger");

        pet.Restyle("galaxy", perks: PetPerks.Plus).ShouldBeTrue();
        pet.PaletteFor(PetPerks.Plus).ShouldBe("galaxy");

        // Подписка закончилась: рисуется обычный окрас, а сохранённый остаётся — продлил Plus, и он вернулся.
        pet.PaletteFor(PetPerks.None).ShouldBe("ginger");
        pet.Palette.ShouldBe("galaxy");
    }

    [Fact]
    public void Plus_accessories_are_open_only_with_plus()
    {
        Pet pet = NewPet();

        pet.AccessoriesFor(PetPerks.None).ShouldNotContain("star");
        pet.Wear("star").ShouldBeFalse();

        pet.AccessoriesFor(PetPerks.Plus).ShouldContain("star");
        pet.AccessoriesFor(PetPerks.Plus).ShouldContain("gradcap");
        pet.Wear("gradcap", PetPerks.Plus).ShouldBeTrue();
    }

    [Fact]
    public void Change_species_to_plus_palette_needs_plus()
    {
        Pet pet = NewPet();

        pet.ChangeSpecies(PetSpecies.Hamster, "panda").ShouldBeFalse();
        pet.ChangeSpecies(PetSpecies.Hamster, "panda", perks: PetPerks.Plus).ShouldBeTrue();
    }

    [Fact]
    public void First_palette_is_never_a_plus_one_and_admin_cannot_drop_the_plus_flag()
    {
        foreach (PetSpecies species in Enum.GetValues<PetSpecies>())
        {
            PetCatalog.Default.IsPlusPalette(species, PetCatalog.Default.FirstPalette(species)).ShouldBeFalse();
        }

        // Администратор сохранил каталог старым клиентом — без флага Plus у встроенного окраса.
        PetPaletteDef galaxy = PetCatalog.Default.Palettes[PetSpecies.Cat].Single(p => p.Key == "galaxy") with { Plus = false, Label = "Космос" };
        var stored = new PetCatalog(
            new Dictionary<PetSpecies, IReadOnlyList<PetPaletteDef>> { [PetSpecies.Cat] = [galaxy] },
            PetCatalog.Default.Accessories,
            PetCatalog.Default.Decor);

        PetCatalog merged = PetCatalog.Merge(stored);
        merged.IsPlusPalette(PetSpecies.Cat, "galaxy").ShouldBeTrue();
        merged.Palettes[PetSpecies.Cat].Single(p => p.Key == "galaxy").Label.ShouldBe("Космос");
    }
}
