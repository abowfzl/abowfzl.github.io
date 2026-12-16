// .NET 9 console program. No database or package required.
// A lock models the atomic check-and-write of a single database statement.
using System;

var first = new Note("Draft", 7);
foreach (bool checkVersion in new[] { false, true })
{
    var store = new Store(first);
    Note a = store.Read(), b = store.Read();
    if (!store.TrySave(a.Revision, "Approved", checkVersion)) throw new Exception();
    bool accepted = store.TrySave(b.Revision, "Needs review", checkVersion);
    Note final = store.Read();
    Console.WriteLine($"{(checkVersion ? "Checked" : "Blind")}: {final}; B saved = {accepted}");
    if (accepted == checkVersion || final != (checkVersion
        ? new Note("Approved", 8) : new Note("Needs review", 9)))
        throw new Exception("Unexpected conflict outcome");
}

// A server that reloads before checking can still lose the user's precondition.
var disconnected = new Store(first);
Note form = disconnected.Read();
disconnected.TrySave(7, "Approved", true);
Note fresh = disconnected.Read();
if (form.Revision == fresh.Revision) throw new Exception();
bool mistaken = disconnected.TrySave(fresh.Revision, "Needs review", true);
if (!mistaken) throw new Exception("Expected a bad update to slip through");
Console.WriteLine("Using the reloaded revision silently accepted the stale form.");

record Note(string Text, int Revision);

sealed class Store(Note initial)
{
    private readonly object gate = new();
    private Note current = initial;
    public Note Read() { lock (gate) return current; }

    public bool TrySave(int expected, string text, bool checkVersion)
    {
        lock (gate)
        {
            if (checkVersion && current.Revision != expected) return false;
            current = new Note(text, checked(current.Revision + 1));
            return true;
        }
    }
}
