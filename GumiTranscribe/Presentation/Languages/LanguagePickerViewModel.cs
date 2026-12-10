using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GumiTranscribe.Presentation.Languages;

/// <summary>A drop-down of languages with its own search box.</summary>
public sealed partial class LanguagePickerViewModel : ObservableObject
{
    private IReadOnlyList<LanguagePickerItem> _items = [];

    /// <summary>Raised with the chosen key when the user picks a language, not when <see cref="Select"/> is called.</summary>
    public event EventHandler<string?>? Picked;

    /// <summary>The key of the chosen language.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text))]
    public partial string? SelectedKey { get; private set; }

    /// <summary>What the closed picker shows: the chosen language's name.</summary>
    public string Text => _items.FirstOrDefault(item => item.Key == SelectedKey)?.Name ?? "";

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>Text typed into the picker's search box.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>The open list, narrowed by the search.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LanguagePickerOption> Options { get; private set; } = [];

    /// <summary>Replaces the languages on offer, in the order given.</summary>
    public void SetItems(IReadOnlyList<LanguagePickerItem> items)
    {
        if (items.SequenceEqual(_items))
        {
            return;
        }

        _items = items;
        OnPropertyChanged(nameof(Text));
        ShowOptions();
    }

    /// <summary>Shows a language as chosen without raising <see cref="Picked"/>.</summary>
    public void Select(string? key) => SelectedKey = key;

    partial void OnSearchChanged(string value) => ShowOptions();

    partial void OnSelectedKeyChanged(string? value) => ShowOptions();

    partial void OnIsOpenChanged(bool value)
    {
        if (!value)
        {
            Search = "";
        }
    }

    [RelayCommand]
    private void Pick(LanguagePickerOption option)
    {
        IsOpen = false;

        if (option.Key != SelectedKey)
        {
            SelectedKey = option.Key;
            Picked?.Invoke(this, option.Key);
        }
    }

    /// <summary>Picks the first option in the list, for Enter in the search box.</summary>
    [RelayCommand]
    private void PickFirst()
    {
        if (Options.Count > 0)
        {
            Pick(Options[0]);
        }
    }

    private void ShowOptions()
    {
        var search = Search.Trim();

        Options = _items
            .Where(item => search.Length == 0
                || (item.Key is not null && item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
            .Select(item => new LanguagePickerOption(item.Key, item.Name, item.Key == SelectedKey, item.DividerAfter && search.Length == 0))
            .ToList();
    }
}
