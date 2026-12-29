using SimpleBitware.AspectNet.Tests.LibraryBase.Aspects;
using SimpleBitware.AspectNet.Tests.LibraryBase.TestClasses;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

[RecordActivity(Priority = 7)]
public class ExtendTestClass<T> : TestClassBase<T>
{
}
