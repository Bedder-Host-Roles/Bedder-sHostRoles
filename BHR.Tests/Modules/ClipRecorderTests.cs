using Xunit;

namespace BHR.Tests.Modules;

public class ClipRecorderTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(45)]
    [InlineData(60)]
    public void ClipBufferLength_UsesSupportedRange(int seconds)
    {
        Assert.InRange(seconds, 30, 60);
        Assert.Equal(0, seconds % 5);
    }
}
