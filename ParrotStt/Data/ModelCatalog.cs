namespace ParrotStt.Data;

public sealed class ModelCatalog(ISettingsStore settings, IModelBenchmarks benchmarks) : IModelCatalog
{
    // Built on every read so a changed repository setting applies to the next download.
    public IReadOnlyList<ModelInfo> Models
    {
        get
        {
            var saved = settings.Load().ModelRepository;
            var repository = ModelRepository.IsValid(saved) ? saved : ModelRepository.Default;

            return _files
                .Select(file => WithScores(file) with { Url = ModelRepository.FileUrl(repository, file.FileName) })
                .ToList();
        }
    }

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
            "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2"),
        Create(
            "turbo",
            "Large v3 Turbo",
            "Most accurate, but the largest and slowest.",
            "ggml-large-v3-turbo.bin",
            1624555275,
            "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69"),
    ];

    private static ModelInfo Create(
        string id,
        string name,
        string description,
        string fileName,
        long sizeBytes,
        string sha256) =>
        new(id, name, description, fileName, ModelRepository.FileUrl(ModelRepository.Default, fileName), sizeBytes, sha256);
}
