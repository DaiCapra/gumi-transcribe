using CommunityToolkit.Mvvm.ComponentModel;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Models;

public sealed partial class ModelRowViewModel : ObservableObject
{
    private const double BytesPerMegabyte = 1024 * 1024;
    private const double MegabytesPerGigabyte = 1024;

    // Lowest score for each grade, best first.
    private static readonly (int Min, string Grade)[] _grades =
    [
        (97, "A+"), (93, "A"), (90, "A−"),
        (87, "B+"), (83, "B"), (80, "B−"),
        (77, "C+"), (73, "C"), (70, "C−"),
        (60, "D"),
    ];

    public ModelRowViewModel(ModelState state)
    {
        Id = state.Id;
        Update(state);
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    [ObservableProperty]
    public partial string Description { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText), nameof(Progress), nameof(ProgressText))]
    public partial long SizeBytes { get; private set; }

    /// <summary>Rough speed, 0 to 100, higher is faster.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(SpeedText), nameof(SpeedLevel), nameof(HasSpeedBar1), nameof(HasSpeedBar2), nameof(HasSpeedBar3),
        nameof(HasSpeedBar4))]
    public partial int SpeedScore { get; private set; }

    /// <summary>Rough accuracy, 0 to 100, higher is more accurate.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccuracyText), nameof(AccuracyGrade), nameof(IsTopGrade))]
    public partial int AccuracyScore { get; private set; }

    /// <summary>Codes of the languages it transcribes, A to Z by English name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LanguageNames), nameof(LanguagesText), nameof(IsMultilingual))]
    public partial IReadOnlyList<string> LanguageCodes { get; private set; } = [];

    /// <summary>The languages it transcribes, each in its own name, in the order of <see cref="LanguageCodes"/>.</summary>
    public IReadOnlyList<string> LanguageNames { get; private set; } = [];

    /// <summary>True when the model has loaded on the GPU on this machine.</summary>
    [ObservableProperty]
    public partial bool RanOnGpu { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress), nameof(ProgressText), nameof(DownloadText), nameof(ShowProgress))]
    public partial long DownloadedBytes { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(CanDownload), nameof(IsDownloading), nameof(CanSetActive), nameof(IsActive), nameof(ShowCheck), nameof(CanDelete),
        nameof(DownloadText), nameof(ShowProgress))]
    public partial ModelStatus Status { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(DownloadText))]
    public partial string? Error { get; private set; }

    /// <summary>True when the model is starred as a favorite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FavoriteToolTip))]
    public partial bool IsFavorite { get; private set; }

    public string FavoriteToolTip => IsFavorite ? Strings.Models_Unfavorite_ToolTip : Strings.Models_Favorite_ToolTip;

    /// <summary>True while this model loads after becoming the active one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheck))]
    public partial bool IsSwitching { get; set; }

    /// <summary>False when the search box filters this row out.</summary>
    [ObservableProperty]
    public partial bool IsVisible { get; set; } = true;

    public string SizeText
    {
        get
        {
            var megabytes = SizeBytes / BytesPerMegabyte;

            return megabytes >= MegabytesPerGigabyte
                ? $"{megabytes / MegabytesPerGigabyte:0.0} GB"
                : $"{Math.Round(megabytes):0} MB";
        }
    }

    /// <summary>A school grade for the accuracy score, or a dash when it was never measured.</summary>
    public string AccuracyGrade =>
        AccuracyScore <= 0 ? "—" : _grades.FirstOrDefault(grade => AccuracyScore >= grade.Min).Grade ?? "F";

    /// <summary>True for the A grades, which get a highlighted badge.</summary>
    public bool IsTopGrade => AccuracyScore >= 90;

    /// <summary>How many of the four speed bars are lit; 0 when speed was never measured.</summary>
    public int SpeedLevel => SpeedScore switch
    {
        <= 0 => 0,
        >= 75 => 4,
        >= 50 => 3,
        >= 25 => 2,
        _ => 1,
    };

    public bool HasSpeedBar1 => SpeedLevel >= 1;

    public bool HasSpeedBar2 => SpeedLevel >= 2;

    public bool HasSpeedBar3 => SpeedLevel >= 3;

    public bool HasSpeedBar4 => SpeedLevel >= 4;

    public bool IsMultilingual => LanguageCodes.Count > 1;

    public string LanguagesText => IsMultilingual ? Strings.Models_Multilingual : string.Format(Strings.Models_OnlyLanguage, LanguageNames.FirstOrDefault());

    partial void OnLanguageCodesChanged(IReadOnlyList<string> value) => LanguageNames = value.Select(LanguageName.NativeOf).ToList();

    public string SpeedText => string.Format(Strings.Models_Speed, SpeedScore);

    public string AccuracyText => string.Format(Strings.Models_Accuracy, AccuracyScore);

    /// <summary>Download progress, 0 to 100.</summary>
    public double Progress => SizeBytes > 0 ? Math.Clamp(DownloadedBytes * 100.0 / SizeBytes, 0, 100) : 0;

    public string ProgressText => $"{Math.Floor(Progress):0}%";

    public bool CanDownload => Status == ModelStatus.NotDownloaded;

    public bool IsDownloading => Status == ModelStatus.Downloading;

    /// <summary>True while downloading and while a cancelled download waits to be resumed.</summary>
    public bool ShowProgress => IsDownloading || (CanDownload && DownloadedBytes > 0);

    public bool CanSetActive => Status == ModelStatus.Downloaded;

    public bool IsActive => Status == ModelStatus.Active;

    /// <summary>The filled check, which a spinner replaces while the model loads.</summary>
    public bool ShowCheck => IsActive && !IsSwitching;

    public bool CanDelete => Status is ModelStatus.Downloaded or ModelStatus.Active;

    public bool HasError => !string.IsNullOrEmpty(Error);

    public string DownloadText => HasError ? Strings.Models_Retry : DownloadedBytes > 0 ? Strings.Models_Resume : Strings.Models_Download;

    /// <summary>
    /// True when the row passes the filters: names match <paramref name="search"/> fuzzily, descriptions only as
    /// plain text, or nearly any letters would match them. A null <paramref name="language"/> matches any model.
    /// </summary>
    public bool Matches(string search, string? language, HardwareFilter hardware)
    {
        var matchesText = FuzzyMatch.Matches(search, Name)
            || Description.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase);
        var matchesLanguage = language is null || LanguageCodes.Contains(language);
        var matchesHardware = hardware switch
        {
            HardwareFilter.Gpu => RanOnGpu,
            HardwareFilter.CpuOnly => !RanOnGpu,
            _ => true,
        };

        return matchesText && matchesLanguage && matchesHardware;
    }

    /// <summary>Shows the text built here again, after the display language changed.</summary>
    public void ShowText()
    {
        OnPropertyChanged(nameof(LanguagesText));
        OnPropertyChanged(nameof(SpeedText));
        OnPropertyChanged(nameof(AccuracyText));
        OnPropertyChanged(nameof(DownloadText));
        OnPropertyChanged(nameof(FavoriteToolTip));
    }

    public void Update(ModelState state)
    {
        Name = state.Name;
        Description = state.Description;
        SizeBytes = state.SizeBytes;
        SpeedScore = state.SpeedScore;
        AccuracyScore = state.AccuracyScore;
        var codes = LanguageOrder.ByEnglishName(state.Languages ?? ["en"]);
        if (!codes.SequenceEqual(LanguageCodes))
        {
            LanguageCodes = codes;
        }
        RanOnGpu = state.RanOnGpu;
        IsFavorite = state.IsFavorite;
        DownloadedBytes = state.DownloadedBytes;
        Status = state.Status;
        Error = state.Error;
    }
}
