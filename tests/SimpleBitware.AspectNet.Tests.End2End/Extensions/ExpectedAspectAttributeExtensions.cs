using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Tests.LibraryBase.Extensions;
using SimpleBitware.AspectNet.Tests.End2End.Helpers;

namespace SimpleBitware.AspectNet.Tests.End2End.Extensions;

public static class ExpectedAspectAttributeExtensions
{
    extension(ExpectedAspectAttribute[] expectedAspectAttributes)
    {
        public IEnumerable<ExpectedActivity> GetActivities()
        {
            var orderedAspects = expectedAspectAttributes
                .Select((attribute, index) => (Attribute: attribute, Index: index))
                .OrderBy(x => x.Attribute.Priority)
                .ThenBy(x => x.Index)
                .Select(x => x.Attribute)
                .ToArray();

            foreach (var aspect in orderedAspects)
            {
                var context = aspect.Context.PartialDeepCopy();
                context.Exception = null;
                context.ReturnValue = null;
                yield return new ExpectedActivity()
                {
                    AspectType = aspect.Type,
                    AspectPriority = aspect.Priority,
                    AspectMethodName = nameof(IAspectNetAttribute.OnEntry),
                    Context = context
                };
            }
        
            foreach (var aspect in orderedAspects.Reverse())
            {
                yield return new ExpectedActivity()
                {
                    AspectType = aspect.Type,
                    AspectPriority = aspect.Priority,
                    AspectMethodName = aspect.Context.Exception == null ? nameof(IAspectNetAttribute.OnSuccess) : nameof(IAspectNetAttribute.OnException),
                    Context = aspect.Context.PartialDeepCopy(),
                };
            
                yield return new ExpectedActivity()
                {
                    AspectType = aspect.Type,
                    AspectPriority = aspect.Priority,
                    AspectMethodName = nameof(IAspectNetAttribute.OnExit),
                    Context = aspect.Context.PartialDeepCopy()
                };
            }
        }

        public IEnumerable<ExpectedActivity> GetExpectedActivitiesForConstructor(ExpectedAspectAttribute[] inheritedAspectAttributes)
        {
            var constructorActivities = expectedAspectAttributes.GetActivities();
            var inheritedActivities = inheritedAspectAttributes.GetActivities();
            return inheritedActivities.Concat(constructorActivities);
        }
    }
}
