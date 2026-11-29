using System.Reflection;

namespace SimpleBitware.AspectNet.Tests.End2End.Extensions;

public static class TypeExtensions
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    
    public static Dictionary<string, object?> GetMethodParameters(this Type type, string methodName)
    {
        var method = type.GetMethod(methodName, Flags);
        if (method is not null)
            return ToParameterDictionary(method);

        var constructor = type.GetConstructor(Flags, []);
        if (constructor is not null)
            return ToParameterDictionary(constructor);

        var propertyMethod = type.GetProperty(methodName, Flags);
        if (propertyMethod is not null)
        {
            if (propertyMethod.GetGetMethod(true) is not null)
                return [];

            var setter = propertyMethod.GetSetMethod(true);
            if (setter is not null)
                return ToParameterDictionary(setter);
        }
        
        return [];
    }

    private static Dictionary<string, object?> ToParameterDictionary(MethodBase method) =>
        method.GetParameters()
            .Select(x => x.Name)
            .Where(x => x is not null)
            .ToDictionary(x => x!, object? (_) => null);
}
