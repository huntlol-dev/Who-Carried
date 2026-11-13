using WhoCarried.Core;

namespace WhoCarried.Tests;

/// <summary>
/// A real HP loss names one phase; a preview names several. The game renumbered the phases in v0.113, so the rule
/// mustn't depend on which number is which.
/// </summary>
public static class HpLossPhasesTests
{
    [Test]
    public static void OneOldPhaseIsReal()
    {
        // v0.111: BeforeOsty = 1, AfterOsty = 2, All = 3
        Check.Equal(true, HpLossPhases.IsSingle(1), "BeforeOsty (old)");
        Check.Equal(true, HpLossPhases.IsSingle(2), "AfterOsty (old)");
        Check.Equal(false, HpLossPhases.IsSingle(3), "All (old) is a preview");
    }

    [Test]
    public static void OneNewPhaseIsReal()
    {
        // v0.113: BeforeWuppy = 1, BeforeOsty = 2, AfterOsty = 4, All = 6
        Check.Equal(true, HpLossPhases.IsSingle(1), "BeforeWuppy");
        Check.Equal(true, HpLossPhases.IsSingle(2), "BeforeOsty (new)");
        Check.Equal(true, HpLossPhases.IsSingle(4), "AfterOsty (new)");
        Check.Equal(false, HpLossPhases.IsSingle(6), "All (new) is a preview");
    }

    [Test]
    public static void NoPhaseIsNotReal() => Check.Equal(false, HpLossPhases.IsSingle(0), "None");
}
