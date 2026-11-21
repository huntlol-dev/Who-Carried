using System.Reflection;

namespace WhoCarried.Core;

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
