using System.Linq.Expressions;
using System.Reflection;

namespace WhoCarried.Core;

public static class FieldBehind
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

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

    public static bool HasField<T, TValue>(string field) => Find<T, TValue>(field) != null;

    private static FieldInfo? Find<T, TValue>(string field)
    {
        for (Type? type = typeof(T); type != null; type = type.BaseType)
            if (type.GetField(field, Instance) is FieldInfo found)
                return typeof(TValue).IsAssignableFrom(found.FieldType) ? found : null;
        return null;
    }
}
