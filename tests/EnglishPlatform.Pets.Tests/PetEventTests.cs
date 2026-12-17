using EnglishPlatform.Pets.Domain;
using Shouldly;

namespace EnglishPlatform.Pets.Tests;

public sealed class PetEventTests
{
    private static readonly PetEvent NewYear = PetEvents.NewYear2027;
    private static readonly DateTimeOffset During = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset After = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private static Pet PetFrom(DateTimeOffset createdAt) => Pet.Adopt(Guid.NewGuid(), PetSpecies.Cat, "ginger", "Пушок", createdAt);

    [Fact]
    public void Everyone_gets_the_hat_during_the_event_and_keeps_it_after()
    {
        Pet old = PetFrom(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        old.AccessoriesFor(PetPerks.None, now: During).ShouldContain("santa");
        old.AccessoriesFor(PetPerks.None, now: After).ShouldContain("santa");
        old.Wear("santa", now: During).ShouldBeTrue();
        old.Accessory.ShouldBe("santa");
    }

    [Fact]
    public void No_hat_before_the_event_or_for_pets_adopted_after_it()
    {
        Pet old = PetFrom(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        old.AccessoriesFor(PetPerks.None, now: NewYear.Start.AddDays(-1)).ShouldNotContain("santa");

        Pet late = PetFrom(After);
        late.AccessoriesFor(PetPerks.None, now: After).ShouldNotContain("santa");
        late.Wear("santa", now: After).ShouldBeFalse();
    }

    [Fact]
    public void Greeting_is_shown_once_and_can_put_the_hat_on()
    {
        Pet pet = PetFrom(During);
        PetEvents.Unseen(pet.SeenEvent, During).ShouldBe(NewYear);

        pet.SeeEvent(NewYear.Key, wear: true, During).ShouldBeTrue();
        pet.Accessory.ShouldBe("santa");
        PetEvents.Unseen(pet.SeenEvent, During).ShouldBeNull();
    }

    [Fact]
    public void Ended_or_unknown_event_cannot_be_seen()
    {
        Pet pet = PetFrom(During);
        pet.SeeEvent(NewYear.Key, wear: true, After).ShouldBeFalse();
        pet.SeeEvent("nope", wear: false, During).ShouldBeFalse();
        pet.Accessory.ShouldBeNull();
        PetEvents.Unseen(pet.SeenEvent, After).ShouldBeNull();
    }
}
