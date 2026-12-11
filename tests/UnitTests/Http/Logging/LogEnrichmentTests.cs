using BuildingBlocks.Http.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace UnitTests.Http.Logging;

public class LogEnrichmentTests
{
    [Fact]
    public void Push_AddsStructuredProperties()
    {
        var sink = new CollectingSink();
        using var logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .WriteTo.Sink(sink)
            .CreateLogger();

        using (LogEnrichment.Push(
                   correlationId: "c1",
                   userId: Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"),
                   videoId: Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1"),
                   eventName: "upload.video.aceito"))
        {
            logger.Information("teste");
        }

        var evt = Assert.Single(sink.Events);
        Assert.Equal("c1", evt.Properties[LogPropertyNames.CorrelationId].ToString().Trim('"'));
        Assert.Equal("upload.video.aceito", evt.Properties[LogPropertyNames.EventName].ToString().Trim('"'));
        Assert.Contains(LogPropertyNames.UserId, evt.Properties.Keys);
        Assert.Contains(LogPropertyNames.VideoId, evt.Properties.Keys);
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
