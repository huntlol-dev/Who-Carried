using System.Reflection;

namespace WhoCarried.Core;

public static class HookPatching
{
    public static bool CanWatch(MethodInfo method) =>
        !method.IsGenericMethod && method.DeclaringType is { IsGenericType: false };
}
