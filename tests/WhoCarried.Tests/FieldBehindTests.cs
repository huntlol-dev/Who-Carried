using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class FieldBehindTests
{
    private sealed class Person(string name) { public string Name { get; } = name; }

    private class Card
    {
        private Person? _owner;
        public Person? Lent;
        public bool Immutable;

        public Card(Person? owner) => _owner = owner;

        public Person? Owner
        {
            get
            {
                if (Immutable) throw new InvalidOperationException("canonical card");
                return Lent ?? _owner;
            }
        }
    }

    private sealed class CharacterCard(Person? owner) : Card(owner);

    private sealed class Renamed(Person owner) { private readonly Person _holder = owner; public Person Owner => _holder; }

    private sealed class WrongType(Person owner)
    {
        private readonly string _owner = "not a person";
        public Person Owner { get; } = owner;
        public override string ToString() => _owner;
    }

    private static readonly Person Matus = new("Matus"), Ludopipa = new("Ludopipa");

    [Test]
    public static void ReadsTheFieldWhenThePropertyIsPatchedToSaySomeoneElse()
    {
        Func<Card, Person?> owner = FieldBehind.Reader<Card, Person>("Owner", "_owner");
        var card = new Card(Matus) { Lent = Ludopipa };
        Check.Equal("Ludopipa", card.Owner?.Name, "the patched property");
        Check.Equal("Matus", owner(card)?.Name, "the real owner");
    }

    [Test]
    public static void AgreesWithThePropertyWhenNothingPatchesIt()
    {
        Func<Card, Person?> owner = FieldBehind.Reader<Card, Person>("Owner", "_owner");
        var card = new Card(Matus);
        Check.Equal(card.Owner?.Name, owner(card)?.Name, "owner");
        Check.Equal(null, owner(new Card(null)), "no owner");
    }

    [Test]
    public static void ReadsTheFieldOnASubclassOfTheCard()
    {
        Func<Card, Person?> owner = FieldBehind.Reader<Card, Person>("Owner", "_owner");
        Check.Equal("Matus", owner(new CharacterCard(Matus) { Lent = Ludopipa })?.Name, "subclass");
    }

    [Test]
    public static void ACardThePropertyRefusesHasTheFieldsNullNotAnError()
    {
        Func<Card, Person?> owner = FieldBehind.Reader<Card, Person>("Owner", "_owner");
        Check.Equal(null, owner(new Card(null) { Immutable = true }), "canonical card");
    }

    [Test]
    public static void FallsBackToThePropertyWhenTheFieldIsGone()
    {
        Func<Renamed, Person?> owner = FieldBehind.Reader<Renamed, Person>("Owner", "_owner");
        Check.Equal("Matus", owner(new Renamed(Matus))?.Name, "renamed field");
        Check.Equal(false, FieldBehind.HasField<Renamed, Person>("_owner"), "found");
    }

    [Test]
    public static void FallsBackToThePropertyWhenTheFieldHoldsSomethingElse()
    {
        Func<WrongType, Person?> owner = FieldBehind.Reader<WrongType, Person>("Owner", "_owner");
        Check.Equal("Matus", owner(new WrongType(Matus))?.Name, "wrong field type");
        Check.Equal(false, FieldBehind.HasField<WrongType, Person>("_owner"), "found");
    }

    [Test]
    public static void SaysWhenTheFieldIsThere()
    {
        Check.Equal(true, FieldBehind.HasField<Card, Person>("_owner"), "found");
    }

    [Test]
    public static void ThrowsWhenThereIsNeitherFieldNorProperty()
    {
        bool threw = false;
        try { FieldBehind.Reader<Person, Person>("Owner", "_owner"); }
        catch (MissingMemberException) { threw = true; }
        Check.Equal(true, threw, "nothing to read");
    }
}
