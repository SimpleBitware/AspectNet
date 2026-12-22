using System.Globalization;

namespace SimpleBitware.AspectNet.Analyzers.Extensions;

internal static class ObjectExtensions
{
    public static bool TryConvertTo<T>(this object? value, out T result)
        where T : struct
    {
        result = default;

        switch (value)
        {
            case null:
                return false;
            case T direct:
                result = direct;
                return true;
        }

        if (typeof(T) == typeof(double))
        {
            if (!TryConvertToDouble(value, out var d)) 
                return false;
            
            result = (T)(object)d;
            return true;
        }

        if (typeof(T) != typeof(long)) 
            return false;
        
        if (!TryConvertToLong(value, out var l)) 
            return false;
        
        result = (T)(object)l;
        return true;

    }

    private static bool TryConvertToDouble(object value, out double result)
    {
        result = 0;

        switch (value)
        {
            case string s:
                return double.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out result);
            case IConvertible:
                try
                {
                    result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    return true;
                }
                catch
                {
                    return false;
                }
            default:
                return false;
        }
    }

    private static bool TryConvertToLong(object value, out long result)
    {
        result = 0;

        switch (value)
        {
            case string s:
                return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
            case IConvertible:
                try
                {
                    result = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                    return true;
                }
                catch
                {
                    return false;
                }
            default:
                return false;
        }
    }
}
