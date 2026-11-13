using WhoCarried.Core;

namespace WhoCarried.Tests;

/// <summary>
/// The game's HoverTip.Id lost its setter in v0.113 (a get-only auto property on a record struct); v0.111 still has
/// one. Setting it must work on both.
/// </summary>
public static class MemberWriteTests
{
    private record struct Settable(string Id) { public string Id { get; set; } = Id; }
    private record struct GetOnly(string Id) { public string Id { get; } = Id; }
    private sealed class NoSuchMember { public int Other { get; } }

    [Test]
    public static void SetsAPropertyWithASetter()
    {
        object boxed = new Settable("old");
        MemberWrite.Set(boxed, "Id", "new");
        Check.Equal("new", ((Settable)boxed).Id, "settable Id");
    }

    [Test]
    public static void SetsAGetOnlyAutoPropertyThroughItsBackingField()
    {
        object boxed = new GetOnly("old");
        MemberWrite.Set(boxed, "Id", "new");
        Check.Equal("new", ((GetOnly)boxed).Id, "get-only Id");
    }

    [Test]
    public static void ThrowsWhenThereIsNothingToSet()
    {
        bool threw = false;
        try { MemberWrite.Set(new NoSuchMember(), "Id", "x"); }
        catch (MissingMemberException) { threw = true; }
        Check.Equal(true, threw, "missing member");
    }
}
