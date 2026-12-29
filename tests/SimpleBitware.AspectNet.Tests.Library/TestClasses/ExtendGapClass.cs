using SimpleBitware.AspectNet.Tests.LibraryBase.Aspects;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

[RecordActivity]
public class ExtendGapClass(decimal initialValue): GapClass(initialValue)
{
    
}
