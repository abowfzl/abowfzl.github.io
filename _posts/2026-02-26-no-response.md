---
title: "A timeout doesn’t have a status code"
date: 2026-02-26 13:15:00 +0330
permalink: /writing/no-response/
categories: [Engineering]
tags: [CSharp, HTTP, Observability]
topic: "C# · HTTP"
excerpt: "A gateway sent 504. A client gave up. A user closed a tab. An eight-case HttpClient experiment keeps those events apart."
header:
  teaser: /assets/images/notes/deadline.jpg
---

Three support tickets say the same thing: “The request timed out.” Here’s what I’d like to see in the traces.

```text
A  GET /report    2.91 s   response   504
B  GET /report    3.00 s   cancelled  budget
C  GET /report    0.18 s   cancelled  caller
```

In [a Stack Overflow answer I wrote in 2022](https://stackoverflow.com/a/72145733), I recommended using an HTTP client factory and deserializing the response into a model. Reading it again, my example starts halfway through the story. It already has a response.

Years later, working on a shared .NET client at Bajet, I had to account for exceptions coming straight out of `SendAsync`. These traces are fictional, but they show why I’d start that answer a line earlier today.

I’d send A to the team looking at the gateway’s upstream dependency. For B I’d check the client’s deadline. For C I might do nothing at all. The person who opened the report may have clicked a different month.

{% include plate.html src="stopwatch.jpg" alt="An analogue mechanical stopwatch standing upright on a stone surface." caption="Elapsed time is easy to record. It takes another signal to know who stopped waiting." source="https://commons.wikimedia.org/wiki/File:Ca_1970_mechanical_stopwatch_by_Herwins_Switzerland.jpg" credit="R. Henrik Nilsson · CC BY 4.0" %}

## What did we actually receive?

**A: the gateway answered.** A 504 is an HTTP response. With ordinary `HttpClient` behavior, `SendAsync` returns an `HttpResponseMessage`. If you call `EnsureSuccessStatusCode()`, the same path can now throw an `HttpRequestException`. A chart based on exception type alone will happily mix the gateway’s reply with connection failures.

**B: our budget expired.** No response headers had reached the handler when its cancellation token fired. There’s no HTTP status to put in the log. Inventing a 504 here would make our gateway dashboard look worse every time we shortened a client deadline.

**C: the caller went away.** The cancelled operation may look almost identical to B inside a catch block. The token for the caller’s request is the extra bit of evidence.

## Keep the two clocks

For one operation I use a distinct cancellation source for the budget. The client in this example is configured with `Timeout.InfiniteTimeSpan` so its own timer doesn’t introduce a third deadline.

```csharp
using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(3));
using var linked = CancellationTokenSource.CreateLinkedTokenSource(
    caller, budget.Token);

try
{
    using var response = await client.SendAsync(
        request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
    // Record the status here. Pass linked.Token to the body read too.
}
catch (OperationCanceledException) when (caller.IsCancellationRequested)
{
    Record("caller_cancelled");
    throw;
}
catch (OperationCanceledException) when (budget.IsCancellationRequested)
{
    Record("budget_expired");
    throw;
}
```

The order of those filters is a policy choice. If both tokens are cancelled by the time the catch block runs, the caller wins in this example. That doesn’t establish which event happened first. Where the distinction matters, keep both flags and the time of each signal. Let a cancellation with neither flag set remain unexplained.

{% include plate.html src="deadlines.svg" alt="On the first line a response arrives before the deadline. The second line stops on the local deadline. The third stops sooner at caller cancellation." caption="A received status and the reason a call ended are separate fields." %}

## The fourth ticket

There’s a point between “we got a response” and “we got the report.” Have the test server send `200 OK`, flush the headers and stop halfway through the JSON.

With `ResponseHeadersRead`, the await on `SendAsync` can already have completed. A timeout applied only to that await won’t bound the body read. And the status really was 200. Throwing that evidence away makes a slow stream hard to distinguish from a slow connection.

For a small report I’d log the stage, elapsed time, HTTP status if known and an outcome such as `invalid_body`. For a large one I’d stream the body and enforce a size limit as well. Neither needs the contents of the report in a log.

## Make the test take zero seconds of simulated time

[NoResponse.cs]({{ '/assets/examples/NoResponse.cs' | relative_url }}){: download="NoResponse.cs" } uses a fake `HttpMessageHandler`. It cancels the exact source the test asks for rather than sleeping and hoping a timer wins. Paste it into a .NET 9 console project as `Program.cs` and run it.

The eight cases include a 504, a transport error, a caller cancellation, an expired budget, both tokens, neither token, bad JSON and a good response. The half-finished stream is a separate integration test: the fake deliberately doesn’t simulate socket buffering.

One last question before adding a retry: was this a read, or did the request ask the other service to change something? A client-side deadline says when we stopped listening. It doesn’t tell us whether the report was already scheduled.

[HttpClient completion options](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpcompletionoption) · [504 Gateway Timeout](https://www.rfc-editor.org/rfc/rfc9110.html#name-504-gateway-timeout)
