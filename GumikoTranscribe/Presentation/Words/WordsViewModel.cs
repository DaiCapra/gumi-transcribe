using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Words;

/// <summary>
/// The user's words, replacements and corrected sentences. Saved shortly after each change, so they count for the
/// next clip without leaving the box first: the hotkey works while the box still has focus.
/// </summary>
public sealed partial class WordsViewModel : LoadableViewModel
{
    /// <summary>Waits for typing to pause before saving, so not every key writes a file.</summary>
    private static readonly TimeSpan _saveDelay = TimeSpan.FromMilliseconds(400);

    private readonly IWordsController _controller;
    private readonly DelayedSave _wordsSave;
    private readonly DelayedSave _correctionsSave;

    public WordsViewModel(IWordsController controller)
    {
        _controller = controller;
        _wordsSave = new DelayedSave(() => _controller.SaveAsync(
            VocabularyText.Split('\n'),
            Replacements.Select(row => new WordReplacement(row.Heard, row.Written)).ToList()));
        _correctionsSave = new DelayedSave(() => _controller.SaveCorrectionsAsync(
            Corrections.Select(row => new SentenceCorrection(row.Wrote, row.Meant)).ToList()));
        Replacements.CollectionChanged += (_, e) => Watch(e, QueueWordsSave);
        Corrections.CollectionChanged += (_, e) => Watch(e, QueueCorrectionsSave);
        _controller.CorrectionAdded += () => RefreshWhenLoaded(LoadContentAsync);
    }

    /// <summary>The terms, one per line.</summary>
    [ObservableProperty]
    public partial string VocabularyText { get; set; } = "";

    public ObservableCollection<ReplacementRowViewModel> Replacements { get; } = [];

    /// <summary>Newest first.</summary>
    public ObservableCollection<CorrectionRowViewModel> Corrections { get; } = [];

    protected override async Task LoadContentAsync()
    {
        var state = await _controller.GetAsync();

        ShowSaved(() =>
        {
            VocabularyText = string.Join(Environment.NewLine, state.Vocabulary);
            Replacements.Clear();
            Corrections.Clear();

            foreach (var replacement in state.Replacements)
            {
                Replacements.Add(new ReplacementRowViewModel { Heard = replacement.Heard, Written = replacement.Written });
            }

            foreach (var correction in state.Corrections)
            {
                Corrections.Add(new CorrectionRowViewModel { Wrote = correction.Wrote, Meant = correction.Meant });
            }
        });
    }

    partial void OnVocabularyTextChanged(string value) => QueueWordsSave();

    [RelayCommand]
    private void AddReplacement() => Replacements.Add(new ReplacementRowViewModel());

    [RelayCommand]
    private void RemoveReplacement(ReplacementRowViewModel row) => Replacements.Remove(row);

    [RelayCommand]
    private void AddCorrection() => Corrections.Insert(0, new CorrectionRowViewModel());

    [RelayCommand]
    private void RemoveCorrection(CorrectionRowViewModel row) => Corrections.Remove(row);

    /// <summary>Listens to the rows added to a list for edits, and saves the list.</summary>
    private static void Watch(NotifyCollectionChangedEventArgs e, Action save)
    {
        foreach (INotifyPropertyChanged row in e.NewItems ?? Array.Empty<INotifyPropertyChanged>())
        {
            row.PropertyChanged += (_, _) => save();
        }

        save();
    }

    private void QueueWordsSave() => Save(_wordsSave.RunAsync);

    private void QueueCorrectionsSave() => Save(_correctionsSave.RunAsync);

    /// <summary>Saves once typing has paused, from what the boxes hold then. A newer change replaces a waiting one.</summary>
    private sealed class DelayedSave(Func<Task> save)
    {
        private CancellationTokenSource? _pending;

        public async Task RunAsync()
        {
            _pending?.Cancel();
            var current = _pending = new CancellationTokenSource();

            try
            {
                await Task.Delay(_saveDelay, current.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await save();
        }
    }
}
