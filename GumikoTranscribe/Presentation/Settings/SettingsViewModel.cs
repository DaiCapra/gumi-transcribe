using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Languages;

namespace GumikoTranscribe.Presentation.Settings;

/// <summary>The app's settings. Each one is saved as soon as it changes.</summary>
public sealed partial class SettingsViewModel : LoadableViewModel
{
    private readonly ISettingsController _controller;
    private readonly IDialogs _dialogs;

    public SettingsViewModel(ISettingsController controller, IDialogs dialogs)
    {
        _controller = controller;
        _dialogs = dialogs;

        _controller.LanguagesChanged += OnLanguagesChanged;
        LanguagePicker.Picked += OnLanguagePicked;
        Translator.Instance.LanguageChanged += OnTextLanguageChanged;
    }

    [ObservableProperty]
    public partial string DataFolder { get; private set; } = "";

    /// <summary>Auto first, then the active model's languages, keyed by code.</summary>
    public LanguagePickerViewModel LanguagePicker { get; } = new();

    /// <summary>False when the active model transcribes one language only, so there is nothing to choose.</summary>
    [ObservableProperty]
    public partial bool CanChooseLanguage { get; private set; } = true;

    /// <summary>What the language picker does, or which language the model is limited to.</summary>
    [ObservableProperty]
    public partial string LanguageToolTip { get; private set; } = Strings.Settings_Language_ToolTip;

    /// <summary>The Windows default first, then the connected microphones.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MicrophoneOption> Microphones { get; private set; } = [];

    [ObservableProperty]
    public partial MicrophoneOption? Microphone { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<SecondsChoice> KeepMicrophoneOpenOptions { get; private set; } = KeepOpenChoices();

    /// <summary>Seconds the microphone stays open after each clip; 0 closes it at once.</summary>
    [ObservableProperty]
    public partial int KeepMicrophoneOpenSeconds { get; set; }

    [ObservableProperty]
    public partial bool UseGpu { get; set; }

    [ObservableProperty]
    public partial bool SkipSilence { get; set; }

    [ObservableProperty]
    public partial bool TranscribeWhileSpeaking { get; set; }

    [ObservableProperty]
    public partial bool ShowTextWhileSpeaking { get; set; }

    [ObservableProperty]
    public partial bool PasteText { get; set; }

    [ObservableProperty]
    public partial bool PasteWhereStarted { get; set; }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Choice> MinimizeOptions { get; private set; } = MinimizeChoices();

    [ObservableProperty]
    public partial bool MinimizeToTray { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Choice> StartupOptions { get; private set; } = StartupChoices();

    [ObservableProperty]
    public partial bool StartMinimized { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Choice> CloseOptions { get; private set; } = CloseChoices();

    [ObservableProperty]
    public partial bool CloseToTray { get; set; }

    [ObservableProperty]
    public partial bool Animations { get; set; }

    /// <summary>Following Windows first, then the languages the app is translated to.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LanguageOption> DisplayLanguages { get; private set; } = [];

    [ObservableProperty]
    public partial LanguageOption? DisplayLanguage { get; set; }

    protected override async Task LoadContentAsync()
    {
        var state = await _controller.GetSettingsAsync();

        Show(state);
        DataFolder = state.DataFolder;
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnLanguagePicked(object? sender, string? code) => await _controller.SetLanguageAsync(code);

    partial void OnMicrophoneChanged(MicrophoneOption? value)
    {
        if (value is not null)
        {
            Save(() => _controller.SetMicrophoneAsync(value.Id));
        }
    }

    partial void OnKeepMicrophoneOpenSecondsChanged(int value) => Save(() => _controller.SetKeepMicrophoneOpenAsync(value));

    partial void OnUseGpuChanged(bool value) => Save(() => _controller.SetUseGpuAsync(value));

    partial void OnSkipSilenceChanged(bool value) => Save(() => _controller.SetSkipSilenceAsync(value));

    partial void OnTranscribeWhileSpeakingChanged(bool value) => Save(() => _controller.SetTranscribeWhileSpeakingAsync(value));

    partial void OnShowTextWhileSpeakingChanged(bool value) => Save(() => _controller.SetShowTextWhileSpeakingAsync(value));

    partial void OnPasteWhereStartedChanged(bool value) => Save(() => _controller.SetPasteWhereStartedAsync(value));

    partial void OnPasteTextChanged(bool value) => Save(() => _controller.SetPasteTextAsync(value));

    partial void OnStartWithWindowsChanged(bool value) => Save(() => _controller.SetStartWithWindowsAsync(value));

    partial void OnMinimizeToTrayChanged(bool value) => Save(() => _controller.SetMinimizeToTrayAsync(value));

    partial void OnStartMinimizedChanged(bool value) => Save(() => _controller.SetStartMinimizedAsync(value));

    partial void OnCloseToTrayChanged(bool value) => Save(() => _controller.SetCloseToTrayAsync(value));

    partial void OnAnimationsChanged(bool value) => Save(() => _controller.SetAnimationsAsync(value));

    partial void OnDisplayLanguageChanged(LanguageOption? value)
    {
        if (value is not null)
        {
            Save(() => _controller.SetDisplayLanguageAsync(value.Code));
        }
    }

    /// <summary>Lists the microphones again, keeping the choice, so one plugged in since loading shows up.</summary>
    [RelayCommand]
    private async Task RefreshMicrophones()
    {
        var microphones = await _controller.GetMicrophonesAsync();

        ShowSaved(() => ShowMicrophones(microphones, Microphone?.Id));
    }

    [RelayCommand]
    private Task OpenDataFolder() => _controller.OpenDataFolderAsync();

    /// <summary>Asks first, then puts every setting back to its default.</summary>
    [RelayCommand]
    private async Task Reset()
    {
        if (!_dialogs.Confirm(Strings.Settings_Reset_Confirm, Strings.Settings_Reset_Yes))
        {
            return;
        }

        await _controller.ResetAsync();
        await RefreshAsync();
    }

    /// <summary>
    /// A language the new model doesn't list shows as what the model uses instead, detecting or its default
    /// language, but stays saved, so switching back to a model that has it picks it up again.
    /// </summary>
    private void Show(SettingsState state)
    {
        ShowSaved(() =>
        {
            LanguagePicker.SetItems(state.Languages.Select(option => LanguagePickerItem.Language(option.Code, option.Name, option.EnglishName ?? option.Name)).ToList());
            LanguagePicker.Select(state.Languages.Any(option => option.Code == state.Language) ? state.Language : state.Languages.FirstOrDefault()?.Code);
            CanChooseLanguage = state.Languages.Count > 1;
            LanguageToolTip = CanChooseLanguage
                ? Strings.Settings_Language_ToolTip
                : string.Format(Strings.Settings_Language_OnlyOne, state.Languages[0].Name);
            ShowMicrophones(state.Microphones ?? [], state.Microphone);
            KeepMicrophoneOpenSeconds = state.KeepMicrophoneOpenSeconds;
            UseGpu = state.UseGpu;
            SkipSilence = state.SkipSilence;
            TranscribeWhileSpeaking = state.TranscribeWhileSpeaking;
            ShowTextWhileSpeaking = state.ShowTextWhileSpeaking;
            PasteText = state.PasteText;
            PasteWhereStarted = state.PasteWhereStarted;
            StartWithWindows = state.StartWithWindows;
            MinimizeToTray = state.MinimizeToTray;
            StartMinimized = state.StartMinimized;
            CloseToTray = state.CloseToTray;
            Animations = state.Animations;
            DisplayLanguages = state.DisplayLanguages ?? [];
            DisplayLanguage = DisplayLanguages.FirstOrDefault(option => option.Code == state.DisplayLanguage)
                ?? DisplayLanguages.FirstOrDefault();
        });
    }

    private void ShowMicrophones(IReadOnlyList<MicrophoneOption> microphones, string? id)
    {
        Microphones = microphones;
        Microphone = microphones.FirstOrDefault(option => option.Id == id) ?? microphones.FirstOrDefault();
    }

    private void OnLanguagesChanged(object? sender, EventArgs e) => RefreshWhenLoaded(RefreshAsync);

    private async Task RefreshAsync() => Show(await _controller.GetSettingsAsync());

    // Text built here, and by the controller, such as Auto and Windows default, is built again in the new language.
    private void OnTextLanguageChanged(object? sender, EventArgs e)
    {
        ShowSaved(() =>
        {
            MinimizeOptions = MinimizeChoices();
            StartupOptions = StartupChoices();
            CloseOptions = CloseChoices();
            KeepMicrophoneOpenOptions = KeepOpenChoices();

            // A new list clears a drop-down's choice; show the settings again.
            OnPropertyChanged(nameof(MinimizeToTray));
            OnPropertyChanged(nameof(StartMinimized));
            OnPropertyChanged(nameof(CloseToTray));
            OnPropertyChanged(nameof(KeepMicrophoneOpenSeconds));
        });

        RefreshWhenLoaded(RefreshAsync);
    }

    private static IReadOnlyList<SecondsChoice> KeepOpenChoices() =>
    [
        new(0, Strings.Settings_KeepOpen_Off),
        new(30, Strings.Settings_KeepOpen_30Seconds),
        new(60, Strings.Settings_KeepOpen_1Minute),
        new(300, Strings.Settings_KeepOpen_5Minutes),
    ];

    private static IReadOnlyList<Choice> MinimizeChoices() =>
        [new(false, Strings.Settings_Taskbar), new(true, Strings.Settings_SystemTray)];

    private static IReadOnlyList<Choice> StartupChoices() =>
        [new(false, Strings.Settings_Normal), new(true, Strings.Settings_Minimized)];

    private static IReadOnlyList<Choice> CloseChoices() =>
        [new(true, Strings.Settings_HideToTray), new(false, Strings.Settings_Quit)];
}
