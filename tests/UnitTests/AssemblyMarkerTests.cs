using BuildingBlocks;

namespace UnitTests;

public class AssemblyMarkerTests
{
    [Fact]
    public void NameIsPackageId()
    {
        Assert.Equal("building-blocks", AssemblyMarker.Name);
    }
}
