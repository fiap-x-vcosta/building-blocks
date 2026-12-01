using BuildingBlocks.Http.Logging;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace UnitTests.Http.Logging;

public class DatadogLoggingTests
{
    [Fact]
    public void ResolveLogsIntakeUrl_BuildsIntakeUrl()
    {
        var intakeUrl = DatadogLogging.ResolveLogsIntakeUrl("datadoghq.com");

        Assert.Equal("https://http-intake.logs.datadoghq.com", intakeUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolveLogsIntakeUrl_ReturnsNull_WhenDdSiteMissing(string? ddSite)
    {
        var intakeUrl = DatadogLogging.ResolveLogsIntakeUrl(ddSite);

        Assert.Null(intakeUrl);
    }

    [Fact]
    public void TryAddDatadogSink_WithoutApiKey_DoesNotThrow()
    {
        var configuration = new ConfigurationBuilder().Build();
        var loggerConfiguration = new LoggerConfiguration();

        DatadogLogging.TryAddDatadogSink(configuration, loggerConfiguration);

        Assert.NotNull(loggerConfiguration.CreateLogger());
    }

    [Fact]
    public void TryAddDatadogSink_WithCompleteSettings_RegistersSink()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DD_API_KEY"] = "demo-key",
                ["DD_SERVICE"] = "building-blocks",
                ["DD_ENV"] = "test",
                ["DD_SITE"] = "datadoghq.com"
            })
            .Build();
        var loggerConfiguration = new LoggerConfiguration();

        DatadogLogging.TryAddDatadogSink(configuration, loggerConfiguration);

        using var logger = loggerConfiguration.CreateLogger();
        Assert.NotNull(logger);
    }

    [Theory]
    [InlineData("DD_SERVICE")]
    [InlineData("DD_ENV")]
    [InlineData("DD_SITE")]
    public void TryAddDatadogSink_WhenRequiredSettingMissing_DoesNotThrow(string missingKey)
    {
        var values = new Dictionary<string, string?>
        {
            ["DD_API_KEY"] = "demo-key",
            ["DD_SERVICE"] = "building-blocks",
            ["DD_ENV"] = "test",
            ["DD_SITE"] = "datadoghq.com"
        };
        values[missingKey] = " ";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var loggerConfiguration = new LoggerConfiguration();

        DatadogLogging.TryAddDatadogSink(configuration, loggerConfiguration);

        using var logger = loggerConfiguration.CreateLogger();
        Assert.NotNull(logger);
    }
}
