using System.Text;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Abstractions;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend.Tests;

public sealed partial class EgoOcgFullDuelTests
{
    private sealed class XunitLoggerFactory(ITestOutputHelper output) : ILoggerFactory
    {
        public void AddProvider(ILoggerProvider provider) { }
        public ILogger CreateLogger(string categoryName) => new XunitLogger(output, categoryName);
        public void Dispose() { }
    }

    private sealed class XunitLogger(ITestOutputHelper output, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            try
            {
                string msg = $"[{logLevel}][{category}] {formatter(state, exception)}";
                if (exception is not null) msg += $" | EX={exception.GetType().Name}: {exception.Message}";
                output.WriteLine(msg);
            }
            catch { }
        }
    }

    private void WireTestLogs()
    {
        AppLog.Configure(new XunitLoggerFactory(output));
    }
}
