using Microsoft.ML.OnnxRuntime;

namespace CastSieve.Tests;

public class OnnxRuntimeTests
{
    [Fact]
    public void NativeLibraryLoadsOnThisOs() =>
        Assert.Contains("CPUExecutionProvider", OrtEnv.Instance().GetAvailableProviders());
}
