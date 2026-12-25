using EnglishPlatform.Users.Domain;
using Shouldly;

namespace EnglishPlatform.Users.Tests;

public sealed class PlusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Plus_is_extended_from_the_later_of_now_and_the_current_end()
    {
        UserProfile profile = UserProfile.CreateDefault(Guid.NewGuid(), Now);
        profile.HasPlus(Now).ShouldBeFalse();

        profile.ExtendPlus(1, 0, Now);
        profile.PlusUntil.ShouldBe(Now.AddMonths(1));
        profile.PlanAt(Now).ShouldBe(SubscriptionPlan.Plus);

        // Продлили до окончания — месяц добавился к концу, а не к «сейчас».
        profile.ExtendPlus(0, 7, Now.AddDays(10));
        profile.PlusUntil.ShouldBe(Now.AddMonths(1).AddDays(7));

        // Закончился и продлили потом — считаем от момента продления.
        DateTimeOffset later = Now.AddMonths(3);
        profile.HasPlus(later).ShouldBeFalse();
        profile.ExtendPlus(1, 0, later);
        profile.PlusUntil.ShouldBe(later.AddMonths(1));

        profile.CancelPlus(later);
        profile.PlanAt(later).ShouldBe(SubscriptionPlan.Free);
    }

    [Fact]
    public void Promo_code_is_normalized_and_limited()
    {
        var promo = new PlusPromoCode(" owl-plus 2026 ", days: 14, maxUses: 1, expiresAt: Now.AddDays(1), note: null, Now);
        promo.Code.ShouldBe("OWLPLUS2026");
        PlusPromoCode.Normalize("owl plus-2026").ShouldBe(promo.Code);

        promo.CanBeUsed(Now).ShouldBeTrue();
        promo.CanBeUsed(Now.AddDays(2)).ShouldBeFalse(); // истёк
        promo.Use();
        promo.CanBeUsed(Now).ShouldBeFalse(); // использования кончились

        var other = new PlusPromoCode("WINTER", 30, 100, null, null, Now);
        other.SetActive(false);
        other.CanBeUsed(Now).ShouldBeFalse();
    }
}
