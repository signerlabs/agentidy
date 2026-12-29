using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// How each provider is asked, and how its answers and errors read. No network here.
///
/// https://platform.claude.com/docs/en/build-with-claude/structured-outputs
/// https://developers.openai.com/api/docs/guides/structured-outputs
/// https://aistudio.google.com/docs/structured-output
/// </summary>
/// <param name="server">Start with `-atProvider http://127.0.0.1:9000` to use a stand-in.</param>
public sealed partial class ProviderCall(APIProvider provider, Uri? server = null)
{
    public APIProvider Provider => provider;

    private string Base => server?.AbsoluteUri.TrimEnd('/') ?? provider switch
    {
        APIProvider.Claude => "https://api.anthropic.com",
        APIProvider.OpenAI => "https://api.openai.com",
        _ => "https://generativelanguage.googleapis.com"
    };

    // MARK: Asking

    /// <summary>Costs nothing, and shows whether the key works.</summary>
    public HttpRequestMessage KeyCheck(string key) => Request(HttpMethod.Get, "v1/models", key);

    public HttpRequestMessage Ask(Guidance.Question question, string message, string model, string key)
    {
        static JsonTable Said(string role, string content) => new() { ["role"] = role, ["content"] = content };
        var (path, body) = provider switch
        {
            APIProvider.Claude => ("v1/messages", new JsonTable
            {
                ["model"] = model, ["max_tokens"] = 32_000, ["system"] = question.Instructions, ["messages"] = new JsonList { Said("user", message) },
                ["output_config"] = new JsonTable { ["effort"] = "medium", ["format"] = new JsonTable { ["type"] = "json_schema", ["schema"] = question.Schema } }
            }),
            APIProvider.OpenAI => ("v1/responses", new JsonTable
            {
                ["model"] = model, ["store"] = false, ["max_output_tokens"] = 25_000, ["reasoning"] = new JsonTable { ["effort"] = "medium" },
                ["input"] = new JsonList { Said("system", question.Instructions), Said("user", message) },
                ["text"] = new JsonTable { ["format"] = new JsonTable { ["type"] = "json_schema", ["name"] = "check", ["strict"] = true, ["schema"] = question.Schema } }
            }),
            _ => ("v1/interactions", new JsonTable
            {
                ["model"] = model, ["store"] = false, ["system_instruction"] = question.Instructions, ["input"] = message,
                ["generation_config"] = new JsonTable { ["thinking_level"] = "high", ["max_output_tokens"] = 32_000 },
                ["response_format"] = new JsonTable { ["type"] = "text", ["mime_type"] = "application/json", ["schema"] = question.Schema }
            })
        };
        var request = Request(HttpMethod.Post, path, key);
        request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Json.Write(body))) { Headers = { ContentType = new MediaTypeHeaderValue("application/json") } };
        return request;
    }

    private HttpRequestMessage Request(HttpMethod method, string path, string key)
    {
        var request = new HttpRequestMessage(method, $"{Base}/{path}");
        // A key with something odd in it is the provider's to refuse.
        void Add(string name, string value) => request.Headers.TryAddWithoutValidation(name, value);
        switch (provider)
        {
            case APIProvider.Claude:
                Add("x-api-key", key);
                Add("anthropic-version", "2026-10-21");
                break;
            case APIProvider.OpenAI: Add("Authorization", $"Bearer {key}"); break;
            default: Add("x-goog-api-key", key); break;
        }
        return request;
    }

    // MARK: Reading

    /// <summary>The JSON the model wrote.</summary>
    /// <exception cref="ProviderException"/>
    public string Answer(byte[] data, int status)
    {
        var body = Json.Table(data) ?? [];
        if (status is < 200 or >= 300) throw new ProviderException(Problem(body.Table("error") ?? [], status));
        string? text;
        switch (provider)
        {
            case APIProvider.Claude:
                if (body.Text("stop_reason") == "schema_enforcement_failed") throw new ProviderException(new ProviderProblem.NotAsAsked());
                text = body.Text("stop_reason") == "end_turn" ? TextIn(body.List("content"), "text") : null;
                break;
            case APIProvider.OpenAI:
                text = body.Text("status") == "completed" ? Steps(body.List("output"), "message").Select(step => TextIn(step.List("content"), "output_text")).OfType<string>().FirstOrDefault() : null;
                break;
            default:
                // An error can also come with a good status.
                if (body.Table("error") is { } error) throw new ProviderException(Problem(error, status));
                text = body.Text("status") == "completed" ? Steps(body.List("steps"), "model_output").Select(step => TextIn(step.List("content"), "text")).OfType<string>().FirstOrDefault() : null;
                break;
        }
        return string.IsNullOrEmpty(text) ? throw new ProviderException(new ProviderProblem.NoAnswer()) : text;
    }

    /// <summary>
    /// How many tokens an answer used, as the provider counts them: what was sent and what was written,
    /// thinking included. An error brings no answer, so nothing was used. Null when an answer doesn't say.
    /// </summary>
    public int? Tokens(byte[] data, int status)
    {
        var body = Json.Table(data) ?? [];
        if (status is < 200 or >= 300 || body.Table("error") is not null) return 0;
        if (body.Table("usage") is not { } usage) return null;
        // Claude gives no sum. What goes through its cache isn't part of the input.
        return (int?)(provider == APIProvider.Claude
            ? usage.Number("input_tokens") + usage.Number("output_tokens") + (usage.Number("cache_creation_input_tokens") ?? 0) + (usage.Number("cache_read_input_tokens") ?? 0)
            : usage.Number("total_tokens"));
    }

    private static IEnumerable<JsonTable> Steps(JsonList? list, string type) => (list ?? []).OfType<JsonTable>().Where(step => step.Text("type") == type);

    private static string? TextIn(JsonList? content, string type)
    {
        List<string> parts = [.. Steps(content, type).Select(step => step.Text("text")).OfType<string>()];
        return parts.Count == 0 ? null : string.Concat(parts);
    }

    internal ProviderProblem Problem(JsonTable error, int status)
    {
        var code = $"{error.Text("type")} {error.Text("code")}".ToLowerInvariant();
        var message = error.Text("message") ?? "";
        // Before the status: "too many" is also how OpenAI says that the money is gone.
        if (status == 402 || NoMoney().IsMatch(code) || message.Contains("credit balance", StringComparison.OrdinalIgnoreCase)) return new ProviderProblem.NoCredit();
        if (status == 401 || message.Contains("api key not valid", StringComparison.OrdinalIgnoreCase)) return new ProviderProblem.BadKey();
        if (status == 413 || code.Contains("context_length") || code.Contains("request_too_large")) return new ProviderProblem.TooLarge();
        if (provider == APIProvider.Gemini && (status is 403 or 404 || code.Contains("quota_exceeded") || code.Contains("failed_precondition"))) return new ProviderProblem.NoAccess();
        if (status == 429 || status >= 500) return new ProviderProblem.Busy();
        if (Refused().IsMatch(code)) return new ProviderProblem.NoAnswer();
        return new ProviderProblem.Other(message.Length == 0 ? $"Error {status}" : message.Prefix(240));
    }

    [GeneratedRegex("insufficient_quota|exhausted|(?:spend|usage)_limit|billing|payment_required")]
    private static partial Regex NoMoney();

    [GeneratedRegex("safety|prohibited|blocklist|content_blocked|recitation|spii")]
    private static partial Regex Refused();
}
