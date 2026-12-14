namespace QuickActionMenu.Infrastructure.Tests;

public sealed class AssemblySmokeTests
{
    [Fact]
    public void Assembly_IsReferenced()
    {
        Assert.NotNull(typeof(AssemblyMarker).Assembly);
    }
}
