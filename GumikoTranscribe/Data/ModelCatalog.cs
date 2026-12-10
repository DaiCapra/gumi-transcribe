namespace GumikoTranscribe.Data;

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
                RunsOnGpu = result.RunsOnGpu == true,
            };
    }

    // Who made each model family, for the About page's credits. Declared before _files: static fields are set in order.
    private static readonly ModelOrigin _whisper = new("Whisper", "OpenAI", "MIT", new Uri("https://github.com/openai/whisper"));
    private static readonly ModelOrigin _cohere = new("Cohere Transcribe", "Cohere Labs", "Apache 2.0", new Uri("https://huggingface.co/CohereLabs"));
    private static readonly ModelOrigin _nvidia = new("Parakeet and Canary", "NVIDIA", "CC BY 4.0", new Uri("https://huggingface.co/nvidia"));
    private static readonly ModelOrigin _parakeetEnglish = new("Parakeet Unified English", "NVIDIA", "NVIDIA Open Model License", new Uri("https://huggingface.co/nvidia/parakeet-unified-en-0.6b"));
    private static readonly ModelOrigin _moondream = new("Parakeet Ultra", "Moondream", "CC BY 4.0", new Uri("https://huggingface.co/moondream/parakeet-ultra"));
    private static readonly ModelOrigin _qwen = new("Qwen3-ASR", "Qwen team, Alibaba Cloud", "Apache 2.0", new Uri("https://huggingface.co/Qwen/Qwen3-ASR-1.7B"));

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

    // Parakeet v3 and Ultra's languages.
    private static readonly string[] _europeanLanguages =
    [
        "en", "bg", "hr", "cs", "da", "nl", "et", "fi", "fr", "de", "el", "hu", "it", "lv", "lt", "mt", "pl", "pt", "ro",
        "ru", "sk", "sl", "es", "sv", "uk",
    ];

    // Speed and accuracy come from benchmarks.json, written by the GumikoTranscribe.Benchmark tool.
    private static readonly ModelInfo[] _files =
    [
        Whisper(
            "tiny",
            "Tiny",
            "Fastest and smallest, but the least accurate.",
            "ggml-tiny.bin",
            77691713,
            "be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21"),
        Whisper(
            "base",
            "Base",
            "Fast and light, a little more accurate than Tiny.",
            "ggml-base.bin",
            147951465,
            "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe"),
        Whisper(
            "small",
            "Small",
            "A good balance of speed and accuracy.",
            "ggml-small.bin",
            487601967,
            "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b"),
        Whisper(
            "medium-q5",
            "Medium (compressed)",
            "More accurate than Small, but slower.",
            "ggml-medium-q5_0.bin",
            539212467,
            "19fea4b380c3a618ec4723c3eef2eb785ffba0d0538cf43f8f235e7b3b34220f"),
        Whisper(
            "turbo-q5",
            "Large v3 Turbo (compressed)",
            "Near-best accuracy at a reasonable speed.",
            "ggml-large-v3-turbo-q5_0.bin",
            574041195,
            "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2",
            _largeV3Languages),
        Whisper(
            "turbo",
            "Large v3 Turbo",
            "Most accurate, but the largest and slowest.",
            "ggml-large-v3-turbo.bin",
            1624555275,
            "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69",
            _largeV3Languages),

        // Handy's pick of the quants, from its catalog (src-tauri/src/catalog/catalog.json).
        Create(
            "cohere",
            "Cohere Transcribe",
            "Very accurate in 14 languages. Pick the language in Settings.",
            _cohere,
            "handy-computer/cohere-transcribe-03-2026-gguf",
            "dfa4adebb64f3076b7b6b90b721275cc069cb421",
            "cohere-transcribe-03-2026-Q8_0.gguf",
            2410655232,
            "931916663432fd895423a4291a8400221802b288967ca2d435fc5e3141c9e71e",
            ["en", "fr", "de", "es", "it", "pt", "nl", "pl", "el", "ar", "ja", "zh", "vi", "ko"],
            detectsLanguage: false),
        Create(
            "parakeet-en",
            "Parakeet English",
            "Fast and accurate English. Runs well on any hardware.",
            _parakeetEnglish,
            "handy-computer/parakeet-unified-en-0.6b-gguf",
            "7e948f21b7bdbac698d3318db9d350f1096f3b6c",
            "parakeet-unified-en-0.6b-Q8_0.gguf",
            731357568,
            "4b50b6dd862bf6e346929aaf4f5eaacec003bfa3f56462d6c874b41ef2f38795",
            ["en"],
            detectsLanguage: false),
        Create(
            "parakeet-v3",
            "Parakeet v3",
            "Fast and accurate in 25 European languages.",
            _nvidia,
            "handy-computer/parakeet-tdt-0.6b-v3-gguf",
            "85ac09ea12fc4b1112fa76810059364bc6adc9de",
            "parakeet-tdt-0.6b-v3-Q8_0.gguf",
            739508576,
            "5859f77944efcd8eafa23a6350731960b2b55b2203df51f319665c807d802cc7",
            _europeanLanguages,
            detectsLanguage: true),
        Create(
            "parakeet-ultra",
            "Parakeet Ultra",
            "The most accurate Parakeet for 25 European languages.",
            _moondream,
            "handy-computer/parakeet-ultra-gguf",
            "39eeb55181f0d354fd934f06e92fd8d5037fed8e",
            "parakeet-ultra-Q8_0.gguf",
            740363168,
            "007a59761e9258779f189df396b50d12b83bb5b79e66df4b955c230d2f2a0a59",
            _europeanLanguages,
            detectsLanguage: true),
        Create(
            "cohere-2-nano",
            "Cohere Transcribe 2 Nano",
            "Fast and accurate in 14 languages on any hardware.",
            _cohere,
            "handy-computer/cohere-transcribe-2.0-nano-gguf",
            "e964315c3683c5c767418452ccce0819f455ac11",
            "cohere-transcribe-2.0-nano-Q8_0.gguf",
            527797280,
            "2afb16bce03e75f2c25aefc3dbc0eaba8734a98a6ddb3bba50147d6b6fcbcd89",
            ["en", "fr", "de", "it", "es", "pt", "el", "nl", "pl", "zh", "ja", "ko", "vi", "ar"],
            detectsLanguage: true),
        Create(
            "canary-flash",
            "Canary Flash",
            "Tiny and fast, in English, German, Spanish and French.",
            _nvidia,
            "handy-computer/canary-180m-flash-gguf",
            "46b86384d1db59108d6e060a0fc00924cb58499f",
            "canary-180m-flash-Q8_0.gguf",
            218447648,
            "f942ab746040b531a29ab78ca3afc8dc9564efd8e4c942b5541e53644be9c408",
            ["en", "de", "es", "fr"],
            detectsLanguage: false),
        Create(
            "parakeet-110m",
            "Parakeet Tiny",
            "Tiny English model, nearly instant even on a CPU.",
            _nvidia,
            "handy-computer/parakeet-tdt_ctc-110m-gguf",
            "9d66d34f9e1594075c5dd72c90c0f4c321b29f21",
            "parakeet-tdt_ctc-110m-Q8_0.gguf",
            135373280,
            "7dd44c74a331d788a4e5f8b16913b3feb29ced22cf5613aad0e0f6cd30516296",
            ["en"],
            detectsLanguage: false),
        Create(
            "qwen3-asr",
            "Qwen3-ASR 1.7B",
            "Top accuracy in 30 languages. Slow without a GPU.",
            _qwen,
            "handy-computer/Qwen3-ASR-1.7B-gguf",
            "92282af1610a2db19d66f2bef1e260f5deca782d",
            "Qwen3-ASR-1.7B-Q8_0.gguf",
            2185030624,
            "9a0d81792dfea2d5f278b8a63deb3ea6e02139ce42c2301f32ea19c4f77526b7",
            [
                "zh", "en", "yue", "ar", "de", "fr", "es", "pt", "id", "it", "ko", "ru", "th", "vi", "ja", "tr", "hi", "ms",
                "nl", "sv", "da", "fi", "pl", "cs", "fil", "fa", "el", "ro", "hu", "mk",
            ],
            detectsLanguage: true),
    ];

    /// <summary>
    /// A model file in a Hugging Face repository. The URL names a commit, not a branch, so a later upload
    /// can't change a file under us; the SHA-256 check would reject it anyway.
    /// </summary>
    private static ModelInfo Create(
        string id,
        string name,
        string description,
        ModelOrigin origin,
        string repository,
        string revision,
        string fileName,
        long sizeBytes,
        string sha256,
        IReadOnlyList<string> languages,
        bool detectsLanguage) =>
        new(
            id,
            name,
            description,
            fileName,
            new Uri($"https://huggingface.co/{repository}/resolve/{revision}/{fileName}"),
            sizeBytes,
            sha256)
        {
            Languages = languages,
            DetectsLanguage = detectsLanguage,
            Origin = origin,
        };

    /// <summary>A Whisper model from whisper.cpp's repository. Whisper always detects the language.</summary>
    private static ModelInfo Whisper(
        string id,
        string name,
        string description,
        string fileName,
        long sizeBytes,
        string sha256,
        IReadOnlyList<string>? languages = null) =>
        Create(
            id,
            name,
            description,
            _whisper,
            "ggerganov/whisper.cpp",
            "5359861c739e955e79d9a303bcbc70fb988958b1",
            fileName,
            sizeBytes,
            sha256,
            languages ?? _whisperLanguages,
            detectsLanguage: true);
}
