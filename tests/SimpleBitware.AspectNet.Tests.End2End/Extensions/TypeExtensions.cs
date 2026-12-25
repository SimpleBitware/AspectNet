using System.Reflection;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.End2End.Extensions;

public static class TypeExtensions
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    
    public static Dictionary<string, AspectNetParameterInfo> GetMethodParameters(this Type type, string methodName)
    {
        var method = type.GetMethod(methodName, Flags);
        if (method is not null)
            return ToParameterDictionary(method);

        var constructor = type.GetConstructor(Flags, []);
        if (constructor is not null)
            return ToParameterDictionary(constructor);

        var propertyMethod = type.GetProperty(methodName, Flags);
        if (propertyMethod is null || propertyMethod.GetGetMethod(true) is not null) 
            return [];

        var setter = propertyMethod.GetSetMethod(true);
        return setter is not null 
            ? ToParameterDictionary(setter) 
            : [];
    }

    private static Dictionary<string, AspectNetParameterInfo> ToParameterDictionary(MethodBase method) =>
        method.GetParameters()
            .Select(x => (x.Name, ParameterInfo: new AspectNetParameterInfo(x.ParameterType, null)))
            .Where(x=>x.Name is not null)
            .ToDictionary(x => x.Name!, x => x.ParameterInfo);
}
