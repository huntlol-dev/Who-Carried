using System.Reflection;

namespace WhoCarried.Core;

/// <summary>
/// Sets a property by name, even one the game has since made get-only: an auto property without a setter still has
/// its compiler-made backing field. Pass the object boxed if it's a struct, and read the result from the same box.
/// </summary>
public static class MemberWrite
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static void Set(object target, string name, object? value)
    {
        Type type = target.GetType();
        if (type.GetProperty(name, Instance) is { CanWrite: true } property)
        {
            property.SetValue(target, value);
            return;
        }
        FieldInfo field = type.GetField($"<{name}>k__BackingField", Instance)
            ?? throw new MissingMemberException(type.FullName, name);
        field.SetValue(target, value);
    }
}
