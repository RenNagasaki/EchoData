using System.Runtime.CompilerServices;
using EchoData.Sharing;
using Xunit.Sdk;

namespace EchoData.Tests.Sharing;

public class RuntimeTypeCheckTests
{
    [Fact]
    public void SharedTupleOfRuntimeTypesPasses()
    {
        RuntimeTypeCheck.AssertRuntimeOnly(typeof(Tuple<Task<string[]>, CancellationTokenSource, StrongBox<int>>));
    }

    [Fact]
    public void LibraryTypeNestedInTheTupleFails()
    {
        var error = Assert.ThrowsAny<XunitException>(() =>
            RuntimeTypeCheck.AssertRuntimeOnly(typeof(Tuple<Task<IDataShare[]>, CancellationTokenSource, StrongBox<int>>)));

        Assert.Contains("EchoData.Sharing.IDataShare (EchoData)", error.Message);
        Assert.DoesNotContain("System.String", error.Message);
    }
}
