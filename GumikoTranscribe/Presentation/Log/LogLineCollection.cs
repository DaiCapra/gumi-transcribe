using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace GumikoTranscribe.Presentation.Log;

/// <summary>
/// A capped list of log lines. A burst of lines is added with one "reset" notification
/// instead of one per line, so the list control redraws once.
/// </summary>
public sealed class LogLineCollection(int capacity) : ObservableCollection<string>
{
    private const int ResetThreshold = 20;

    public void AddLines(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        if (lines.Count < ResetThreshold)
        {
            foreach (var line in lines)
            {
                Add(line);

                if (Count > capacity)
                {
                    RemoveAt(0);
                }
            }

            return;
        }

        var items = (List<string>)Items;
        items.AddRange(lines);

        if (items.Count > capacity)
        {
            items.RemoveRange(0, items.Count - capacity);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
