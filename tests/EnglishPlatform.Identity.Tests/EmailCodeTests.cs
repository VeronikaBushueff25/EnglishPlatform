using EnglishPlatform.Identity.Domain;
using Shouldly;

namespace EnglishPlatform.Identity.Tests;

public sealed class EmailCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Right_code_works_once()
    {
        EmailCode code = EmailCode.Issue(Guid.NewGuid(), EmailCodePurpose.ConfirmEmail, "hash", Now);
        code.TryUse("hash", Now.AddMinutes(1)).ShouldBeTrue();
        code.TryUse("hash", Now.AddMinutes(2)).ShouldBeFalse();
    }

    [Fact]
    public void Code_burns_after_five_wrong_attempts()
    {
        EmailCode code = EmailCode.Issue(Guid.NewGuid(), EmailCodePurpose.ResetPassword, "hash", Now);
        for (int i = 0; i < EmailCode.MaxAttempts; i++)
        {
            code.TryUse("wrong", Now).ShouldBeFalse();
        }

        code.TryUse("hash", Now).ShouldBeFalse();
    }

    [Fact]
    public void Code_expires_and_can_be_cancelled()
    {
        EmailCode late = EmailCode.Issue(Guid.NewGuid(), EmailCodePurpose.ConfirmEmail, "hash", Now);
        late.TryUse("hash", Now + EmailCode.Lifetime).ShouldBeFalse();

        EmailCode replaced = EmailCode.Issue(Guid.NewGuid(), EmailCodePurpose.ConfirmEmail, "hash", Now);
        replaced.Cancel(Now);
        replaced.TryUse("hash", Now).ShouldBeFalse();
    }
}
