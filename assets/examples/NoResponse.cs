// .NET 9. A fake handler makes this test deterministic: no network or timer.
using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

foreach (var (test, expected) in new (string, string)[] {
    ("gateway", "HTTP 504"), ("transport", "no response"),
    ("budget", "local budget"), ("caller", "caller cancelled"),
    ("invalid", "invalid body"), ("ok", "accepted"),
    ("both", "caller cancelled"), ("unknown", "unclassified cancellation")
})
{
    using var caller = new CancellationTokenSource();
    using var budget = new CancellationTokenSource();
    using var client = new HttpClient(new Fake(test, caller, budget))
        { Timeout = Timeout.InfiniteTimeSpan };
    string result = await Observe(client, caller.Token, budget.Token);
    Console.WriteLine($"{test}: {result}");
    if (result != expected) throw new Exception("Expected " + expected);
}

static async Task<string> Observe(HttpClient client, CancellationToken caller,
                                 CancellationToken budget)
{
    using var link = CancellationTokenSource.CreateLinkedTokenSource(caller, budget);
    bool received = false;
    try
    {
        using var response = await client.GetAsync("https://example.invalid/status",
            HttpCompletionOption.ResponseHeadersRead, link.Token);
        received = true;
        if (!response.IsSuccessStatusCode) return $"HTTP {(int)response.StatusCode}";
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(link.Token));
        return json.RootElement.ValueKind == JsonValueKind.Object &&
            json.RootElement.TryGetProperty("ready", out var ready) &&
            ready.ValueKind == JsonValueKind.True ? "accepted" : "unexpected body";
    }
    catch (OperationCanceledException) when (caller.IsCancellationRequested)
    { return "caller cancelled"; }
    catch (OperationCanceledException) when (budget.IsCancellationRequested)
    { return "local budget"; }
    catch (OperationCanceledException) { return "unclassified cancellation"; }
    catch (HttpRequestException) { return received ? "body read failed" : "no response"; }
    catch (JsonException) { return "invalid body"; }
}

sealed class Fake(string test, CancellationTokenSource caller, CancellationTokenSource budget)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken ct)
    {
        if (test is "caller" or "both") caller.Cancel();
        if (test is "budget" or "both") budget.Cancel();
        ct.ThrowIfCancellationRequested();
        if (test == "unknown") throw new OperationCanceledException();
        if (test == "transport") throw new HttpRequestException("No headers received");
        return Task.FromResult(new HttpResponseMessage(
            test == "gateway" ? HttpStatusCode.GatewayTimeout : HttpStatusCode.OK)
        {
            Content = new StringContent(test == "invalid" ? "not JSON" : "{\"ready\":true}")
        });
    }
}
