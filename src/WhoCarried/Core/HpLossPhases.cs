namespace WhoCarried.Core;

/// <summary>
/// The game's HP-loss phases are flags. Real damage settles one phase at a time; a preview names several at once.
/// The numbers aren't fixed: v0.111 has BeforeOsty = 1 and AfterOsty = 2, while v0.113 adds BeforeWuppy = 1 and moves
/// them to 2 and 4. An enum value is compiled into this DLL, so compare the shape (exactly one flag), never a number.
/// </summary>
public static class HpLossPhases
{
    public static bool IsSingle(int phases) => phases != 0 && (phases & (phases - 1)) == 0;
}
