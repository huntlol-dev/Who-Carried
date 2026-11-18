using System.Linq.Expressions;
using System.Reflection;

namespace WhoCarried.Core;

/// <summary>
/// Reads a property's value straight from the private field behind it, so a patch another mod puts on the getter
/// doesn't change the answer. Guard Allies makes CardModel.Owner name the teammate a card is aimed at while it plays;
/// the field still holds the player who played and paid for it. Falls back to the property when this game version
/// has no such field (or one of another type), so a rename costs only the patched case.
/// </summary>
public static class FieldBehind
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>A fast reader for <paramref name="field"/> on <typeparamref name="T"/> (or a base type), else <paramref name="property"/>.</summary>
    /// <exception cref="MissingMemberException">Neither exists.</exception>
    public static Func<T, TValue?> Reader<T, TValue>(string property, string field) where TValue : class
    {
        ParameterExpression item = Expression.Parameter(typeof(T), "item");
        Expression read;
        if (Find<T, TValue>(field) is FieldInfo found)
            read = Expression.Field(item, found);
        else if (typeof(T).GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { CanRead: true } prop &&
                 typeof(TValue).IsAssignableFrom(prop.PropertyType))
            read = Expression.Property(item, prop);
        else
            throw new MissingMemberException(typeof(T).FullName, property);
        return Expression.Lambda<Func<T, TValue?>>(Expression.Convert(read, typeof(TValue)), item).Compile();
    }

    /// <summary>Whether <typeparamref name="T"/> has the field, holding a <typeparamref name="TValue"/> (for the start-up log).</summary>
    public static bool HasField<T, TValue>(string field) => Find<T, TValue>(field) != null;

    private static FieldInfo? Find<T, TValue>(string field)
    {
        for (Type? type = typeof(T); type != null; type = type.BaseType)
            if (type.GetField(field, Instance) is FieldInfo found)
                return typeof(TValue).IsAssignableFrom(found.FieldType) ? found : null;
        return null;
    }
}
