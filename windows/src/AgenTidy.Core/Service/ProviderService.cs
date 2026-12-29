using System.Globalization;

namespace AgenTidy.Core;

/// <summary>Checks a setup with the user's own API key. Everything goes straight to the provider.</summary>
/// <param name="handler">Stands in for the network in tests.</param>
public sealed class ProviderService(ProviderCall call, string key, HttpMessageHandler? handler = null)
{
    // Neither remembers anything nor follows a redirect, which would take the key along.
    private static readonly HttpClient network = new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };

    private readonly HttpClient client = handler is null ? network : new(handler, false) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>How long to wait before the second try when the provider is busy. Twice as long before each one after that.</summary>
    public TimeSpan Pause { get; init; } = TimeSpan.FromSeconds(3);

    private readonly Lock counting = new();

    /// <summary>
    /// What the answers used of the user's key so far, also those that could not be used. Null once one
    /// came without a count: part of a sum would look like all of it.
    /// </summary>
    public int? Tokens { get; private set; } = 0;

    /// <summary>New keys may only ask for so much in a minute.</summary>
    private const int MostAtOnce = 6;
    private const int MostTries = 6;

    /// <summary>Only a clear no counts. Some keys may not list models, and a check shows the rest.</summary>
    /// <exception cref="ProviderException"/>
    public async Task CheckKeyAsync(CancellationToken stop = default)
    {
        var (data, response) = await SendAsync(call.KeyCheck(key), 20, stop);
        if (!response.IsSuccessStatusCode && call.Problem(Json.Table(data)?.Table("error") ?? [], (int)response.StatusCode) is ProviderProblem.BadKey problem) throw new ProviderException(problem);
    }

    /// <summary>
    /// Checks the parts of a setup side by side. When one of them fails there is no result, as the setup
    /// would look healthy when nobody looked at all of it.
    /// </summary>
    /// <exception cref="ProviderException"/>
    public async Task<IReadOnlyList<CheckAnswer.Problem>> CheckAsync(CheckInput input, Guidance guidance, CancellationToken stop = default)
    {
        var models = new Models([.. new[] { call.Provider.RawValue, call.Provider.RawValue + "Free" }.Select(name => guidance.Models.GetValueOrDefault(name)).OfType<string>()]);
        var parts = input.Parts;
        var done = new IReadOnlyList<CheckReview.Passed>[parts.Count];
        var next = -1;
        ProviderException? failure = null;
        using var all = CancellationTokenSource.CreateLinkedTokenSource(stop);
        async Task WorkAsync()
        {
            while (Interlocked.Increment(ref next) is var index && index < parts.Count)
            {
                try
                {
                    done[index] = await CheckAsync(parts[index], guidance, models, all.Token);
                }
                catch (ProviderException error)
                {
                    Interlocked.CompareExchange(ref failure, error, null);
                    await all.CancelAsync();
                    return;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
        await Task.WhenAll(Enumerable.Range(0, MostAtOnce).Select(_ => WorkAsync()));
        stop.ThrowIfCancellationRequested();
        return failure is null ? CheckReview.Gather(done) : throw failure;
    }

    /// <summary>Finds problems in one part, then has them reviewed.</summary>
    private async Task<IReadOnlyList<CheckReview.Passed>> CheckAsync(CheckPart part, Guidance guidance, Models models, CancellationToken stop)
    {
        var answer = await AskAsync(guidance.Check, part.Message(), models, RawAnswer.Read, stop);
        var own = part.OwnPaths;
        List<CheckAnswer.Problem> problems = [.. new AnswerChecker(part, guidance.Statements).Check(answer).Where(problem => problem.Evidence.Any(quote => own.Contains(quote.Path)))];
        if (problems.Count == 0) return [];
        var review = new CheckReview(problems, part, guidance.Statements);
        return review.Apply(await AskAsync(guidance.Review, review.Message(), models, CheckReview.Read, stop));
    }

    private async Task<T> AskAsync<T>(Guidance.Question question, string message, Models models, Func<JsonTable, T> read, CancellationToken stop)
    {
        for (var tries = 1; ; tries++)
        {
            var model = models.Current ?? throw new ProviderException(new ProviderProblem.NoAnswer());
            var wait = TimeSpan.Zero;
            try
            {
                var (data, response) = await SendAsync(call.Ask(question, message, model, key), 300, stop);
                if (response.Headers.TryGetValues("Retry-After", out var values) && double.TryParse(values.First(), CultureInfo.InvariantCulture, out var seconds)) wait = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 60));
                lock (counting) Tokens += call.Tokens(data, (int)response.StatusCode);
                var text = call.Answer(data, (int)response.StatusCode);
                try
                {
                    return read(Json.Table(text) ?? throw new FormatException());
                }
                catch (FormatException)
                {
                    throw new ProviderException(new ProviderProblem.NotAsAsked());
                }
            }
            catch (ProviderException error)
            {
                switch (error.Problem)
                {
                    // Google keeps its best model from keys without billing.
                    case ProviderProblem.NoAccess when models.GiveUp(model): tries = 0; break;
                    case ProviderProblem.Busy when tries < MostTries:
                        var pause = Pause * (1 << (tries - 1));
                        await Task.Delay(wait > pause ? wait : pause, stop);
                        break;
                    case ProviderProblem.NotAsAsked when tries == 1: break;
                    case ProviderProblem.NotAsAsked: throw new ProviderException(new ProviderProblem.NoAnswer());
                    default: throw;
                }
            }
        }
    }

    private async Task<(byte[] Data, HttpResponseMessage Response)> SendAsync(HttpRequestMessage request, int seconds, CancellationToken stop)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        try
        {
            using (request)
            using (var response = await client.SendAsync(request, timeout.Token)) return (await response.Content.ReadAsByteArrayAsync(timeout.Token), response);
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException && !stop.IsCancellationRequested)
        {
            throw new ProviderException(new ProviderProblem.Offline());
        }
    }

    /// <summary>The models to ask, the best one first. What one question learns about them holds for all.</summary>
    private sealed class Models(List<string> names)
    {
        public string? Current
        {
            get
            {
                lock (names) return names.FirstOrDefault();
            }
        }

        /// <summary>False when there is no other one.</summary>
        public bool GiveUp(string name)
        {
            lock (names)
            {
                if (names.Count > 1 && names[0] == name) names.RemoveAt(0);
                return names.FirstOrDefault() != name;
            }
        }
    }
}
