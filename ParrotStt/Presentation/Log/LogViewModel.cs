using System.Collections.Concurrent;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Log;

public sealed partial class LogViewModel : ObservableObject
{
    public const int Capacity = 5000;

    private readonly ILogController _controller;
    private readonly SynchronizationContext? _context;
    private readonly ConcurrentQueue<LogLine> _pending = new();
    private long _lastNumber;
    private int _flushScheduled;

    public LogViewModel(ILogController controller)
    {
        _controller = controller;
        _context = SynchronizationContext.Current;

        // Subscribe before reading the backlog so no line falls between the two;
        // line numbers filter out any that arrive both ways.
        _controller.Added += OnAdded;

        foreach (var line in controller.GetLines())
        {
            _pending.Enqueue(line);
        }

        Flush();
    }

    public LogLineCollection Lines { get; } = new(Capacity);

    public string GetAllText() => string.Join(Environment.NewLine, Lines);

    [RelayCommand]
    private void Clear()
    {
        _controller.Clear();
        Lines.Clear();
    }

    // Lines can arrive from any thread and in bursts. They are queued here and moved to the
    // list in one batch per UI-thread turn, so heavy logging never floods the UI with updates.
    private void OnAdded(LogLine line)
    {
        _pending.Enqueue(line);

        if (_context is null || _context == SynchronizationContext.Current)
        {
            Flush();
        }
        else if (Interlocked.Exchange(ref _flushScheduled, 1) == 0)
        {
            _context.Post(_ => Flush(), null);
        }
    }

    private void Flush()
    {
        Interlocked.Exchange(ref _flushScheduled, 0);

        var batch = new List<string>();
        while (_pending.TryDequeue(out var line))
        {
            if (line.Number > _lastNumber)
            {
                _lastNumber = line.Number;
                batch.Add(line.Text);
            }
        }

        Lines.AddLines(batch);
    }
}
