using System.Net;
using System.Text;
using System.Web;

namespace CrippledToe.Portfolio.Tests;

/// <summary>Answers Kraken calls with canned JSON and records every request. Unknown pairs fail like Kraken's do.</summary>
internal sealed class FakeKrakenHandler : HttpMessageHandler
{
    private readonly Dictionary<string, Queue<string>> _answers = new(StringComparer.Ordinal);

    public List<(string Path, string Body, HttpRequestMessage Request)> Requests { get; } = [];

    /// <summary>The next answer for a method, e.g. <c>BalanceEx</c> or <c>OHLC:XMR/EUR:15</c>; the last one repeats.</summary>
    public FakeKrakenHandler On(string call, string result) => Queue(call, $$"""{"error":[],"result":{{result}}}""");

    public FakeKrakenHandler Fail(string call, string error) => Queue(call, $$"""{"error":["{{error}}"]}""");

    public FakeKrakenHandler Candles(string pair, int minutes, params (DateTimeOffset Start, string Close)[] oldestFirst) => On(
        $"OHLC:{pair}:{minutes}",
        $$"""{"{{pair}}":[{{string.Join(',', oldestFirst.Select(c => $"[{c.Start.ToUnixTimeSeconds()},\"1\",\"1\",\"1\",\"{c.Close}\",\"1\",\"1\",3]"))}}],"last":1}""");

    private FakeKrakenHandler Queue(string call, string body)
    {
        if (!_answers.TryGetValue(call, out var queue)) _answers[call] = queue = new Queue<string>();
        queue.Enqueue(body);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (_answers)
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add((path, body, request));
            var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
            var call = path.Split('/')[^1] + (query["pair"] is { } pair ? $":{pair}:{query["interval"]}" : "");
            var answer = !_answers.TryGetValue(call, out var queue) ? """{"error":["EQuery:Unknown asset pair"]}"""
                : queue.Count > 1 ? queue.Dequeue() : queue.Peek();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }
}
