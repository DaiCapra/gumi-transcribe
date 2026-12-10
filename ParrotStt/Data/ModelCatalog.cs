namespace ParrotStt.Data;

public sealed class ModelCatalog(IModelBenchmarks benchmarks) : IModelCatalog
{
    public IReadOnlyList<ModelInfo> Models => _files.Select(WithScores).ToList();

    // A result measured on a different file, such as an older upload, does not count.
    private ModelInfo WithScores(ModelInfo model)
    {
        var result = benchmarks.Find(model.Id);

        return result is null || !string.Equals(result.Sha256, model.Sha256, StringComparison.OrdinalIgnoreCase)
            ? model
            : model with
            {
                SpeedScore = ModelScores.Speed(result.RealTimeFactor),
                AccuracyScore = ModelScores.Accuracy(result.WordErrorRate),
            };
    }

    // The multilingual Whisper models' languages, as transcribe.cpp names them. Large v3 added Cantonese.
    // Declared before _files: static fields are set in order.
    private static readonly string[] _whisperLanguages =
    [
        "af", "am", "ar", "as", "az", "ba", "be", "bg", "bn", "bo", "br", "bs", "ca", "cs", "cy", "da", "de", "el",
        "en", "es", "et", "eu", "fa", "fi", "fo", "fr", "gl", "gu", "haw", "ha", "he", "hi", "hr", "ht", "hu", "hy",
        "id", "is", "it", "ja", "jw", "ka", "kk", "km", "kn", "ko", "la", "lb", "ln", "lo", "lt", "lv", "mg", "mi",
        "mk", "ml", "mn", "mr", "ms", "mt", "my", "ne", "nl", "nn", "no", "oc", "pa", "pl", "ps", "pt", "ro", "ru",
        "sa", "sd", "si", "sk", "sl", "sn", "so", "sq", "sr", "su", "sv", "sw", "ta", "te", "tg", "th", "tk", "tl",
        "tr", "tt", "uk", "ur", "uz", "vi", "yi", "yo", "zh",
    ];

    private static readonly string[] _largeV3Languages = [.. _whisperLanguages, "yue"];

    // Speed and accuracy come from benchmarks.json, written by the ParrotStt.Benchmark tool.
    private static readonly ModelInfo[] _files =
    [
        Create(
            "tiny",
            "Tiny",
            "Fastest and smallest, but the least accurate.",
            "ggml-tiny.bin",
            77691713,
            "be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21"),
        Create(
            "base",
            "Base",
            "Fast and light, a little more accurate than Tiny.",
            "ggml-base.bin",
            147951465,
            "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe"),
        Create(
            "small",
            "Small",
            "A good balance of speed and accuracy.",
            "ggml-small.bin",
            487601967,
            "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b"),
        Create(
            "medium-q5",
            "Medium (compressed)",
            "More accurate than Small, but slower.",
            "ggml-medium-q5_0.bin",
            539212467,
            "19fea4b380c3a618ec4723c3eef2eb785ffba0d0538cf43f8f235e7b3b34220f"),
        Create(
            "turbo-q5",
            "Large v3 Turbo (compressed)",
            "Near-best accuracy at a reasonable speed.",
            "ggml-large-v3-turbo-q5_0.bin",
            574041195,
            "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2",
            _largeV3Languages),
        Create(
            "turbo",
            "Large v3 Turbo",
            "Most accurate, but the largest and slowest.",
            "ggml-large-v3-turbo.bin",
            1624555275,
            "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69",
            _largeV3Languages),

        // Handy's pick of the quants, from its catalog (src-tauri/src/catalog/catalog.json).
        new(
            "cohere",
            "Cohere Transcribe",
            "Very accurate in 14 languages. Pick the language in Settings.",
            "cohere-transcribe-03-2026-Q8_0.gguf",
            ModelRepository.FileUrl(
                ModelRepository.CohereTranscribe,
                ModelRepository.CohereTranscribeRevision,
                "cohere-transcribe-03-2026-Q8_0.gguf"),
            2410655232,
            "931916663432fd895423a4291a8400221802b288967ca2d435fc5e3141c9e71e")
        {
            Languages = ["en", "fr", "de", "es", "it", "pt", "nl", "pl", "el", "ar", "ja", "zh", "vi", "ko"],
        },
    ];

    private static ModelInfo Create(
        string id,
        string name,
        string description,
        string fileName,
        long sizeBytes,
        string sha256,
        IReadOnlyList<string>? languages = null) =>
        new(
            id,
            name,
            description,
            fileName,
            ModelRepository.FileUrl(ModelRepository.WhisperCpp, ModelRepository.WhisperCppRevision, fileName),
            sizeBytes,
            sha256)
        {
            Languages = languages ?? _whisperLanguages,
            DetectsLanguage = true,
        };
}
