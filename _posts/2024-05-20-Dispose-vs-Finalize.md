---
title: "When does C# actually close the file?"
categories: [CSharp]
tags: [CSharp-Dispose, CSharp-Finalize, CSharp]
topic: "C# · Resource lifetime"
last_modified_at: 2026-12-16 10:00:00 +0330
excerpt: "A report is ready to send, but the writer still has it open. The fix is one pair of braces, not a call to the garbage collector."
header:
  teaser: /assets/images/notes/dispose.jpg
---

Spot the problem in this export:

```csharp
void Export(string path)
{
    using var writer = new StreamWriter(path);
    writer.WriteLine("product,quantity");
    SendReport(path);
}
```

There’s a `using` right there. So why might the recipient get an empty file?

A **using declaration** disposes the writer at the end of the enclosing scope. In this example, that’s after `SendReport` returns. The writer may still be holding the header in its buffer when the sender opens the file. Depending on sharing settings, the second open might fail altogether.

## Put the boundary where the handoff happens

```csharp
void Export(string path)
{
    using (var writer = new StreamWriter(path))
    {
        writer.WriteLine("product,quantity");
    }

    SendReport(path);
}
```

Now the writer flushes and closes the file before the sender tries to read it. If writing throws, the compiler-generated cleanup still attempts to dispose the writer and the exception skips the send. Calling `Flush()` alone would push buffered data out but leave the writer open.

{% include plate.html src="lifetimes.svg" alt="The using scope ends with Dispose. Separately, an unreachable managed object becomes eligible for garbage collection." caption="You choose where the writer closes. The runtime decides when to reclaim its memory." %}

<aside class="margin-note" markdown="1">
**A useful review trick**

Cover the last brace of the method with your hand. Read from the line that says `using var` down to the next operation that needs the file. Is the writer still alive at that point?
</aside>

## Why a finalizer won’t rescue this export

A finalizer runs on the runtime’s schedule, if it runs at all before the process exits. It can’t know that the very next line of my method is about to send an attachment. Nor should I rely on a finalizer to flush another managed object’s buffers.

For an ordinary class that owns a disposable writer, I’d implement `IDisposable` and dispose that writer. If I were wrapping a raw operating-system handle, I’d look for a suitable [SafeHandle](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.safehandle) before considering a finalizer of my own.

There’s one more question I ask when reviewing this code: **Who opened the stream?** If the caller passed it in and expects to keep writing, use a writer overload with `leaveOpen: true` and make that ownership decision clear to both sides.

[The C# using statement](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/using) · [Implementing Dispose](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-dispose)
