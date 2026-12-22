namespace SimpleBitware.AspectNet.Analyzers.Extensions;

internal static class ObjectExtensions
{
    public static bool TryConvertToDouble(this object? value, out double result)
    {
        switch (value)
        {
            case int i:
                result = i;
                return true;
            case long l:
                result = l;
                return true;
            case double d:
                result = d;
                return true;
            case float f:
                result = f;
                return true;
            case short s:
                result = s;
                return true;
            case byte b:
                result = b;
                return true;
            default:
                result = 0;
                return false;
        }
    }
}
