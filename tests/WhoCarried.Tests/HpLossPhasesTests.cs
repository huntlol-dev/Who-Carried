using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class HpLossPhasesTests
{
    [Test]
    public static void OneOldPhaseIsReal()
    {
        Check.Equal(true, HpLossPhases.IsSingle(1), "BeforeOsty (old)");
        Check.Equal(true, HpLossPhases.IsSingle(2), "AfterOsty (old)");
        Check.Equal(false, HpLossPhases.IsSingle(3), "All (old) is a preview");
    }

    [Test]
    public static void OneNewPhaseIsReal()
    {
        Check.Equal(true, HpLossPhases.IsSingle(1), "BeforeWuppy");
        Check.Equal(true, HpLossPhases.IsSingle(2), "BeforeOsty (new)");
        Check.Equal(true, HpLossPhases.IsSingle(4), "AfterOsty (new)");
        Check.Equal(false, HpLossPhases.IsSingle(6), "All (new) is a preview");
    }

    [Test]
    public static void NoPhaseIsNotReal() => Check.Equal(false, HpLossPhases.IsSingle(0), "None");
}
