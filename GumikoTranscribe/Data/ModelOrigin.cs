namespace GumikoTranscribe.Data;

/// <summary>Who made a model and under what license, for credits. Models from one family share it.</summary>
/// <param name="Family">The model family, such as "Whisper".</param>
/// <param name="Author">Who trained it, such as "OpenAI".</param>
/// <param name="License">The license's short name, such as "MIT".</param>
/// <param name="Url">The original model's page.</param>
public sealed record ModelOrigin(string Family, string Author, string License, Uri Url);
