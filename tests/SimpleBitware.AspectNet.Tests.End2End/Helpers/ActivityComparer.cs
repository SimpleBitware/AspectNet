namespace SimpleBitware.AspectNet.Tests.End2End.Helpers;

public class ActivityComparer : Comparer<ExpectedActivity>
{
    public static ActivityComparer Instance { get; } = new();

    public override int Compare(ExpectedActivity? x, ExpectedActivity? y)
    {
        if (x is null || y is null)
            return 1;

        var isEqual =
            x.AspectType == y.AspectType &&
            x.AspectPriority == y.AspectPriority &&
            x.AspectMethodName == y.AspectMethodName &&
            x.Context.ClassType == y.Context.ClassType &&
            x.Context.MemberName == y.Context.MemberName &&
            x.Context.ReturnType == y.Context.ReturnType &&
            x.Context.Parameters.Keys.SequenceEqual(y.Context.Parameters.Keys) &&
            x.Context.Instance == y.Context.Instance &&
            x.Context.Exception?.GetType() == y.Context.Exception?.GetType() &&
            x.Context.ReturnValue?.ToString() == y.Context.ReturnValue?.ToString() &&
            x.Context.Data.Count == y.Context.Data.Count &&
            x.Context.Data.All(data => y.Context.Data.TryGetValue(data.Key, out var value) && Equals(data.Value, value));

        return isEqual ? 0 : 1;
    }
}
