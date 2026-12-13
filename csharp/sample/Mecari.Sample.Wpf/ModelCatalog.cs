using System.IO;
using Mecari.WebDemo;

namespace Mecari.Sample.Wpf;

/// <summary>
/// The released Mecari models found in the models directory. Each model gets
/// its own <see cref="MecariWebDemoEngine"/>, loaded on first use (loading is
/// not thread-safe, analysis is).
/// </summary>
public sealed class ModelCatalog
{
    private static readonly (string Id, string Label, bool Pitch)[] KnownModels =
    [
        ("mecari_prons_pitch", "発音＋アクセント", true),
        ("mecari_readings_pitch", "読み＋アクセント", true),
        ("mecari_prons", "発音", false),
        ("mecari_readings", "読み", false),
        ("mecari_tenji", "点字用の読み", false),
    ];

    private const string PronAlignerFile = "mecari_pron_aligner.bin";

    public ModelCatalog(string modelsDir)
    {
        ModelsDir = modelsDir;
        string alignerPath = Path.Combine(modelsDir, PronAlignerFile);
        byte[]? aligner = File.Exists(alignerPath) ? File.ReadAllBytes(alignerPath) : null;
        foreach ((string id, string label, bool pitch) in KnownModels)
        {
            string path = Path.Combine(modelsDir, id + ".bin.xz");
            if (File.Exists(path)) Available.Add(new Entry(id, label, pitch, path, aligner));
        }
        if (Available.Count == 0)
        {
            throw new FileNotFoundException(
                $"No Mecari model (*.bin.xz) in {modelsDir}. Download the released models into that directory, " +
                "or pass --models <dir> / set MECARI_MODELS_DIR.");
        }
        DefaultModelId = Available[0].Id;
    }

    public string ModelsDir { get; }

    public string DefaultModelId { get; }

    public List<Entry> Available { get; } = [];

    public Entry? Find(string id) => Available.FirstOrDefault(m => m.Id == id);

    /// <summary>--models, else MECARI_MODELS_DIR, else the nearest csharp/.models above the current directory.</summary>
    public static string FindModelsDir(string? configured)
    {
        if (!string.IsNullOrEmpty(configured)) return Path.GetFullPath(configured);
        string? env = Environment.GetEnvironmentVariable("MECARI_MODELS_DIR");
        if (!string.IsNullOrEmpty(env)) return Path.GetFullPath(env);
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                foreach (string candidate in new[] { Path.Combine(dir.FullName, ".models"),
                                                     Path.Combine(dir.FullName, "csharp", ".models") })
                {
                    if (Directory.Exists(candidate)) return candidate;
                }
            }
        }
        return Path.GetFullPath(".models");
    }

    public sealed class Entry(string id, string label, bool hasPitchAccent, string path, byte[]? pronAligner)
    {
        private readonly Lazy<MecariWebDemoEngine> _engine = new(() =>
        {
            var engine = new MecariWebDemoEngine();
            engine.LoadModelFile(id, path);
            if (pronAligner is not null) engine.LoadPronAlignerBytes(pronAligner);
            return engine;
        }, LazyThreadSafetyMode.ExecutionAndPublication);

        public string Id => id;
        public string Label => label;
        public bool HasPitchAccent => hasPitchAccent;
        public bool IsLoaded => _engine.IsValueCreated;
        public MecariWebDemoEngine Engine => _engine.Value;
    }
}
