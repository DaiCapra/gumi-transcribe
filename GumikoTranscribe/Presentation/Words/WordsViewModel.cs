using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Words;

/// <summary>
/// The user's words and replacements. Saved shortly after each change, so they count for the next clip without
/// leaving the box first: the hotkey works while the box still has focus.
/// </summary>
public sealed partial class WordsViewModel : LoadableViewModel
{
    /// <summary>Waits for typing to pause before saving, so not every key writes the settings file.</summary>
    private static readonly TimeSpan _saveDelay = TimeSpan.FromMilliseconds(400);

    private readonly IWordsController _controller;
    private CancellationTokenSource? _pendingSave;

    public WordsViewModel(IWordsController controller)
    {
        _controller = controller;
        Replacements.CollectionChanged += (_, e) =>
        {
            foreach (ReplacementRowViewModel row in e.NewItems ?? Array.Empty<ReplacementRowViewModel>())
            {
                row.PropertyChanged += OnRowChanged;
            }

            foreach (ReplacementRowViewModel row in e.OldItems ?? Array.Empty<ReplacementRowViewModel>())
            {
                row.PropertyChanged -= OnRowChanged;
            }

            QueueSave();
        };
    }

    /// <summary>The terms, one per line.</summary>
    [ObservableProperty]
    public partial string VocabularyText { get; set; } = "";

    public ObservableCollection<ReplacementRowViewModel> Replacements { get; } = [];

    protected override async Task LoadContentAsync()
    {
        var state = await _controller.GetAsync();

        ShowSaved(() =>
        {
            VocabularyText = string.Join(Environment.NewLine, state.Vocabulary);
            Replacements.Clear();

            foreach (var replacement in state.Replacements)
            {
                Replacements.Add(new ReplacementRowViewModel { Heard = replacement.Heard, Written = replacement.Written });
            }
        });
    }

    partial void OnVocabularyTextChanged(string value) => QueueSave();

    [RelayCommand]
    private void AddReplacement() => Replacements.Add(new ReplacementRowViewModel());

    [RelayCommand]
    private void RemoveReplacement(ReplacementRowViewModel row) => Replacements.Remove(row);

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => QueueSave();

    /// <summary>Saves both lists once typing has paused, from what the boxes hold then.</summary>
    private void QueueSave() => Save(async () =>
    {
        _pendingSave?.Cancel();
        _pendingSave = new CancellationTokenSource();
        var token = _pendingSave.Token;

        try
        {
            await Task.Delay(_saveDelay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        var terms = VocabularyText.Split('\n');
        var replacements = Replacements.Select(row => new WordReplacement(row.Heard, row.Written)).ToList();

        await _controller.SaveAsync(terms, replacements);
    });
}
