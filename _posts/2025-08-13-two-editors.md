---
title: "The revision went up. My edit still disappeared."
date: 2025-08-13 18:20:00 +0330
permalink: /writing/two-editors/
categories: [Engineering]
lab: edits
tags: [CSharp, EF Core, Concurrency]
topic: "C# · EF Core"
excerpt: "Two editors load revision 7. Both hit Save. Try the race, then follow the missing comparison from an HTML form to the SQL that should have refused it."
header:
  teaser: /assets/images/notes/editors.jpg
---

Open the same note in two tabs. In the first, change “Draft” to “Approved.” In the second, change it to “Needs review.” Save both, one after the other.

The revision starts at 7 and finishes at 9. Nobody saw an error. If you ask the first editor whether the system worked, the answer depends on when they refresh the page.

I worked on automatic row-version increments in a shared .NET data layer at Bajet. The two tabs below are a smaller problem I use to explain what that mechanism buys you on its own.

{% include editors.html %}

## Two meanings of “version”

A counter can tell us that a row changed. To stop the second editor overwriting the first, the write needs to say *which version the editor saw*.

Compare these two updates. In both, the database owns the increment.

```sql
UPDATE notes
SET body = @text, revision = revision + 1
WHERE id = @id;
```

```sql
UPDATE notes
SET body = @text, revision = revision + 1
WHERE id = @id AND revision = @seen;
```

The second statement has a useful failure mode. If the first editor has already changed revision 7 to 8, the second editor’s update matches zero rows. The comparison and the write happen together. There’s no gap between a check in C# and a later unconditional update.

A zero-row result can also mean the row was deleted. I’d fetch the current state before telling the user which happened.

## How a perfectly good check gets the wrong number

In a desktop application, a change tracker might have been watching the same object since the user opened the form. A web request is different. By the time the browser sends its edit, the context that loaded the page is long gone.

Imagine this sequence:

1. The browser sends the edited body and the revision it saw: **7**.
2. The API loads the current note. EF Core starts tracking it at **8**.
3. The handler copies the new body and calls `SaveChangesAsync`.

Even if `Revision` is a concurrency token, what does EF know? It knows the row was at 8 when this request loaded it. Unless I tell it otherwise, **8 is the value it will use in the comparison**.

{% include plate.html src="revision.svg" alt="The browser remembers revision 7. The API just read revision 8. Only comparing against 7 preserves the edit precondition." caption="The original value in the change tracker and the original value on the user’s screen can come from different reads." %}

For an application-managed integer I’d configure the property explicitly:

```csharp
modelBuilder.Entity<Note>()
    .Property(n => n.Revision)
    .IsConcurrencyToken();
```

Then, in a handler that has already checked access to the note:

```csharp
var note = await db.Notes.SingleAsync(n => n.Id == id, ct);
var revision = db.Entry(note).Property(n => n.Revision);

revision.OriginalValue = form.Revision;
note.Body = form.Body;
revision.CurrentValue = checked(form.Revision + 1);

await db.SaveChangesAsync(ct);
```

This example owns the increment in the handler. If a save interceptor already increments revisions, do it there **instead**, including the case where a stale edit would otherwise look unchanged to the tracker. Inspect the emitted SQL in a test. You want the old value in the predicate, not just a new number in the assignment.

SQL Server’s database-generated `rowversion` is another option. It’s a binary value managed by the database. Don’t apply the integer increment above to it.

## What I’d put on the screen

On a `DbUpdateConcurrencyException`, I’d keep the submitted text. Load the current version separately, show both, and let the editor decide whether to merge. For a conditional HTTP request using `If-Match`, a failed precondition maps to **412**. An API that carries the revision in its own form contract might instead report a **409** conflict.

The worst “fix” here is a loop that reloads the newest revision and immediately retries the same text. That’s the blind save again, with an extra round trip.

[Run the two-editor model in C#]({{ '/assets/examples/TwoEditors.cs' | relative_url }}){: download="TwoEditors.cs" }. Replace `Program.cs` in a .NET 9 console project and run `dotnet run`. A lock stands in for one atomic database statement. The third case deliberately feeds the store the revision from the new request. Watch which mistake slips through.

[EF Core: resolving concurrency conflicts](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) · [HTTP If-Match](https://www.rfc-editor.org/rfc/rfc9110.html#name-if-match)
