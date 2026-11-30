using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ArrayPoolPerformance.IntegrationTests;

public sealed class CollectingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _messages = new();

    public IReadOnlyCollection<string> Messages => _messages.ToArray();

    public ILogger CreateLogger(string categoryName)
    {
        return new CollectingLogger(categoryName, _messages);
    }

    public void Dispose()
    {
    }

    private sealed class CollectingLogger : ILogger
    {
        private readonly string _categoryName;
        private readonly ConcurrentQueue<string> _messages;

        public CollectingLogger(string categoryName, ConcurrentQueue<string> messages)
        {
            _categoryName = categoryName;
            _messages = messages;
        }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull
        {
            return NullScope.Instance;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            string text = formatter(state, exception);
            _messages.Enqueue($"{_categoryName}: {text}");
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();

        public void Dispose()
        {
        }
    }
}
