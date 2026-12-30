namespace SimpleBitware.AspectNet.Aspects.Cache.Runtime;

/// <summary>
/// Specifies the scope used to identify cached member executions.
/// </summary>
public enum CachePolicy
{
    /// <summary>
    /// Shares cached values across all instances of the declaring class.
    /// </summary>
    PerClass,

    /// <summary>
    /// Keeps cached values separate for each class instance.
    /// </summary>
    PerInstance
}
