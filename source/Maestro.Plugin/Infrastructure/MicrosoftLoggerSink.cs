using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;

namespace Maestro.Plugin.Infrastructure;

/// <summary>
/// Writes the Serilog logs to a Microsoft logger. The extension host collects the Microsoft logs, thus the Maestro logs
/// show in the Extension Manager.
/// </summary>
/// <remarks>
/// The extension sets the logger when it starts, and removes it when it stops. Without a logger, the sink does not write
/// the logs. Do not add this sink to the Serilog logger that gets the Microsoft logs: then the logs go round in a loop.
/// </remarks>
public sealed class MicrosoftLoggerSink : ILogEventSink
{
    // Serilog calls Emit on any thread
    ILogger? _logger;

    public void SetLogger(ILogger? logger) => Volatile.Write(ref _logger, logger);

    public void Emit(LogEvent logEvent)
    {
        var logger = Volatile.Read(ref _logger);
        logger?.Log(ToLogLevel(logEvent.Level), logEvent.Exception, "{Message}", logEvent.RenderMessage());
    }

    static LogLevel ToLogLevel(LogEventLevel level) => level switch
    {
        LogEventLevel.Verbose => LogLevel.Trace,
        LogEventLevel.Debug => LogLevel.Debug,
        LogEventLevel.Information => LogLevel.Information,
        LogEventLevel.Warning => LogLevel.Warning,
        LogEventLevel.Error => LogLevel.Error,
        LogEventLevel.Fatal => LogLevel.Critical,
        _ => LogLevel.None
    };
}
