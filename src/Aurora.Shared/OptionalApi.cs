using System;
using System.Collections.Generic;
using System.Reflection;

namespace Aurora.Shared;

/// <summary>Keep optional UI enhancements local to the members available in this game build.</summary>
internal static class OptionalApi
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly HashSet<string> Reported = new();

    private static void Unavailable(Type type, string name)
    {
        string id = type.Name+"."+name;
        if (Reported.Add(id)) Console.WriteLine($"[Aurora] Optional member unavailable: {id}. Keeping the game default.");
    }

    internal static T? Read<T>(object instance, string name) where T : class
    {
        Type type = instance.GetType();
        try
        {
            var property = type.GetProperty(name, Instance);
            if (property?.GetMethod != null && property.GetIndexParameters().Length == 0 &&
                typeof(T).IsAssignableFrom(property.PropertyType))
                return property.GetValue(instance) as T;
        }
        catch (Exception error) when (error is AmbiguousMatchException or TargetInvocationException or MemberAccessException) { }
        Unavailable(type, name);
        return null;
    }

    internal static T? Field<T>(Type type, string name) where T : class
    {
        try
        {
            var field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (field != null && typeof(T).IsAssignableFrom(field.FieldType)) return field.GetValue(null) as T;
        }
        catch (Exception error) when (error is AmbiguousMatchException or TypeInitializationException or MemberAccessException) { }
        Unavailable(type, name);
        return null;
    }

    internal static bool Invoke(object instance, string name)
    {
        Type type = instance.GetType();
        try
        {
            var method = type.GetMethod(name, Instance, Type.EmptyTypes);
            if (method?.ReturnType == typeof(void) && !method.ContainsGenericParameters)
            {
                method.Invoke(instance, null);
                return true;
            }
        }
        catch (Exception error) when (error is AmbiguousMatchException or TargetInvocationException or MemberAccessException) { }
        Unavailable(type, name);
        return false;
    }
}
