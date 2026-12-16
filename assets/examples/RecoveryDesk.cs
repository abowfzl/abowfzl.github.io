// .NET 9. Policy model, not a Hangfire server or a durable queue.
using System;
using System.Linq;
using System.Threading.Tasks;

foreach (var (job, expected) in new (string, string)[] {
    ("Processing", "Wait"), ("Enqueued", "Wait"), ("Scheduled", "Wait"),
    ("Awaiting", "Wait"), ("Unknown", "Investigate"), ("Succeeded", "Reconcile"),
    ("Failed", "Claim"), ("Deleted", "Claim"), ("Missing", "Claim")
})
{
    var ticket = new Ticket();
    var decision = ticket.Inspect(job);
    if (decision != expected) throw new Exception(job);
    Console.WriteLine($"{job}: {decision}");
}

// Two recovery scans read the same business row. Only one may create intent.
var item = new Ticket();
int seen = item.Generation;
var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
    Task.Run(() => item.Claim(seen, "Failed"))));
if (results.Count(x => x) != 1 || item.Intent != seen + 1) throw new Exception();
if (item.Complete(seen)) throw new Exception("Stale completion accepted");
if (!item.Complete(seen + 1) || item.Claim(seen + 1, "Failed")) throw new Exception();
Console.WriteLine("Claims: 1. Late completion: refused. Terminal row: left alone.");

sealed class Ticket
{
    private readonly object gate = new();
    public int Generation { get; private set; } = 8;
    public int? Intent { get; private set; }
    private bool done;
    // Assume the grace period elapsed and the operation is safe to repeat.
    public string Inspect(string job) => job switch {
        "Processing" or "Scheduled" or "Awaiting" or "Enqueued" => "Wait",
        "Succeeded" => "Reconcile",
        "Failed" or "Deleted" or "Missing" => "Claim",
        _ => "Investigate"
    };

    public bool Claim(int seen, string job)
    {
        lock (gate)
        {
            if (done || Intent != null || seen != Generation || Inspect(job) != "Claim")
                return false;
            Intent = ++Generation;
            return true;
        }
    }

    public bool Complete(int workerGeneration)
    {
        lock (gate)
        {
            if (done || workerGeneration != Generation) return false;
            done = true;
            Intent = null;
            return true;
        }
    }
}
