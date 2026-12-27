namespace AgenTidy.Core;

/// <summary>The newest guidance this PC has: the one that came with the app, or one from the server.</summary>
public sealed class GuidanceStore(Launch launch)
{
    private const string Tag = "guidance tag";

    private static readonly Lazy<Guidance> own = new(() =>
    {
        using var stream = typeof(GuidanceStore).Assembly.GetManifestResourceStream("Guidance.json")!;
        using var data = new MemoryStream();
        stream.CopyTo(data);
        return Guidance.Read(data.ToArray())!;
    });

    private readonly string file = Paths.Join(launch.DataFolder, "guidance.json");
    private Guidance? saved;
    private bool hasLooked;

    public Guidance Current => Saved is { } newer && string.CompareOrdinal(newer.Version, own.Value.Version) > 0 ? newer : own.Value;

    private Guidance? Saved
    {
        get
        {
            if (!hasLooked) saved = Files.Read(file) is { } data ? Guidance.Read(data) : null;
            hasLooked = true;
            return saved;
        }
    }

    /// <summary>Asks the server for something newer. Without an answer the old one is good enough.</summary>
    public async Task RefreshAsync(AgenTidyService service)
    {
        try
        {
            var tag = Saved is null ? null : launch.Settings.Text(Tag);
            if (await service.GuidanceAsync(tag) is not var (data, newTag) || Guidance.Read(data) is not { } guidance) return;
            Files.WriteWhole(file, data);
            saved = guidance;
            launch.Settings.Set(Tag, newTag);
        }
        catch (Exception error) when (error is ServiceException || Files.IsExpected(error)) { }
    }
}
