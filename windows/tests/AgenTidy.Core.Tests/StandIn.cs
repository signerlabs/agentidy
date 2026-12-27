using System.Net;
using System.Text;

namespace AgenTidy.Core.Tests;

/// <summary>Answers in place of the network.</summary>
public sealed class StandIn(Func<StandIn.Asked, (int Status, string Body)> answer) : HttpMessageHandler
{
    public sealed record Asked(string Method, string Url, IReadOnlyDictionary<string, string> Headers, string Body);

    private readonly Lock gate = new();
    public List<Asked> Requests { get; } = [];

    /// <summary>These answers, one after the other.</summary>
    public StandIn(IEnumerable<(int, string)> answers) : this(InTurn(new Queue<(int, string)>(answers))) { }

    private static Func<Asked, (int, string)> InTurn(Queue<(int, string)> answers) => _ => answers.TryDequeue(out var next) ? next : (500, "{}");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is { } content ? await content.ReadAsStringAsync(cancellationToken) : "";
        var asked = new Asked(request.Method.Method, request.RequestUri!.AbsoluteUri, request.Headers.ToDictionary(header => header.Key, header => string.Join(' ', header.Value), StringComparer.OrdinalIgnoreCase), body);
        lock (gate)
        {
            Requests.Add(asked);
            var (status, text) = answer(asked);
            return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }
}
