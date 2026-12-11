using System.Collections.Concurrent;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Log;

public sealed partial class LogViewModel : LoadableViewModel
{
    public const int Capacity = 5000;

    private readonly ILogController _controller;
    private readonly ConcurrentQueue<LogLine> _pending = new();
    private long _lastNumber;
    private int _flushScheduled;
    private bool _backlogShown;

    public LogViewModel(ILogController controller)
    {
        _controller = controller;

        // Subscribed from the start, before the backlog is read, so no line falls between
        // the two; line numbers filter out any that arrive both ways.
        _controller.Added += OnAdded;
    }

    public LogLineCollection Lines { get; } = new(Capacity);

    internal event Action<int, string>? TextUpdated;

    protected override async Task LoadContentAsync()
    {
        var backlog = await _controller.GetLinesAsync();

        Show(backlog);
        _backlogShown = true;
        Flush();
    }

    public string GetAllText() => string.Join(Environment.NewLine, Lines);

    [RelayCommand]
    private void Clear()
    {
        _controller.Clear();
        var oldLength = TextUpdated is null ? 0 : GetAllText().Length;
        Lines.Clear();
        TextUpdated?.Invoke(oldLength, string.Empty);
    }

    // Lines can arrive from any thread and in bursts. They are queued here and moved to the
    // list in one batch per UI-thread turn, so heavy logging never floods the UI with updates.
    private void OnAdded(LogLine line)
    {
        _pending.Enqueue(line);

        // New lines wait in the queue until the older backlog is on screen, to keep the order.
        if (!Volatile.Read(ref _backlogShown))
        {
            return;
        }

        if (Ui.IsCurrent)
        {
            Flush();
        }
        else if (Interlocked.Exchange(ref _flushScheduled, 1) == 0)
        {
            Ui.Post(Flush);
        }
    }

    private void Flush()
    {
        Interlocked.Exchange(ref _flushScheduled, 0);

        var lines = new List<LogLine>();
        while (_pending.TryDequeue(out var line))
        {
            lines.Add(line);
        }

        Show(lines);
    }

    private void Show(IReadOnlyList<LogLine> lines)
    {
        var batch = new List<string>();
        foreach (var line in lines)
        {
            if (line.Number > _lastNumber)
            {
                _lastNumber = line.Number;
                batch.Add(line.Text);
            }
        }

        if (batch.Count == 0)
        {
            return;
        }

        var retained = Math.Min(Lines.Count, Math.Max(0, Capacity - batch.Count));
        var removed = Lines.Count - retained;
        var removedLength = 0;
        for (var i = 0; i < removed; i++)
        {
            removedLength += Lines[i].Length;
            if (i + 1 < Lines.Count)
            {
                removedLength += Environment.NewLine.Length;
            }
        }

        Lines.AddLines(batch);
        if (TextUpdated is not null)
        {
            var appended = string.Join(Environment.NewLine, batch.TakeLast(Capacity));
            TextUpdated(removedLength, retained > 0 ? Environment.NewLine + appended : appended);
        }
    }
}
