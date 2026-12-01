using BuildingBlocks.Http.ProblemDetails;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace UnitTests.Http.ProblemDetails;

public class ProblemDetailsServiceCollectionExtensionsTests
{
    [Fact]
    public void AddBuildingBlocksProblemDetails_RegistersFilterAndMappings()
    {
        var services = new ServiceCollection();

        services.AddBuildingBlocksProblemDetails(options =>
            options.Map<InvalidDataException>(404, "Not Found"));
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<ProblemDetailsExceptionFilter>());
        Assert.True(
            provider.GetRequiredService<IOptions<ExceptionProblemDetailsOptions>>()
                .Value.Mappings.ContainsKey(typeof(InvalidDataException)));
    }

    [Fact]
    public void AddBuildingBlocksProblemDetails_WithoutConfigure_RegistersEmptyOptions()
    {
        var services = new ServiceCollection();

        services.AddBuildingBlocksProblemDetails();
        using var provider = services.BuildServiceProvider();

        Assert.Empty(
            provider.GetRequiredService<IOptions<ExceptionProblemDetailsOptions>>().Value.Mappings);
    }
}
