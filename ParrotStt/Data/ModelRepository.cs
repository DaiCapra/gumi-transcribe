using System.Text.RegularExpressions;

namespace ParrotStt.Data;

/// <summary>Rules for the Hugging Face repository that model files come from.</summary>
public static partial class ModelRepository
{
    public const string Default = "ggerganov/whisper.cpp";

    public static bool IsValid(string? repository) =>
        repository is not null && Pattern().IsMatch(repository);

    public static Uri FileUrl(string repository, string fileName) =>
        new($"https://huggingface.co/{repository}/resolve/main/{fileName}");

    [GeneratedRegex(@"^[A-Za-z0-9][\w.-]*/[A-Za-z0-9][\w.-]*$")]
    private static partial Regex Pattern();
}
