---
title: "Before you replace Single with First"
categories: [CSharp]
tags: [CSharp, singleordefault, single, internals]
topic: "C# · LINQ"
last_modified_at: 2026-12-16 10:00:00 +0330
excerpt: "How far does LINQ really have to read? A short iterator makes the difference between finding one match and proving it’s unique visible."
header:
  teaser: /assets/images/notes/single.jpg
---

A customer can have several addresses but only one default. A query for the default address starts throwing after an import. Someone proposes changing `SingleOrDefault` to `FirstOrDefault`.

The exception disappears. Which address will the next parcel go to?

That’s the question I’d ask before looking at a benchmark. “Give me a match” and “tell me if there’s more than one” are different requests.

{% include plate.html src="single-results.svg" alt="First and Single throw on no match. SingleOrDefault returns null for a reference type. Both Single methods throw on multiple matches." caption="Results for a sequence of non-null reference values. For an int, the default is 0, which could also be a real result." %}

## Watch the iterator

Here’s a way to see what LINQ to Objects reads without opening the debugger. Run one query at a time in a console application.

```csharp
static IEnumerable<int> Trace()
{
    foreach (var n in new[] { 1, 2, 3, 4, 5 })
    {
        Console.WriteLine($"Read {n}");
        yield return n;
    }
}

var result = Trace().SingleOrDefault(n => n % 2 == 0);
```

Before you run it, does the iterator ever reach 5?

<details class="margin-note" markdown="1">
<summary>Reveal the trace for four queries</summary>

- With `First(n => n % 2 == 0)`, the trace stops at **2**. The first even number is enough.
- With `SingleOrDefault(n => n % 2 == 0)`, it stops at **4** and throws. The second match is enough to prove the data violates the rule.
- With `Single(n => n == 2)`, it reads all five values. The last one might have been another 2.

There’s an interesting fourth case. Remove the predicate entirely: `Trace().Single()`. The second element settles the question. On a list, LINQ can often inspect the count directly. The blanket claim that *Single always reads the entire sequence* misses both cases.

</details>

## Back to the parcel

If the business rule really is “at most one default,” I’d keep `SingleOrDefault`, repair the imported records and enforce uniqueness in storage. If the rule is “use the most recently confirmed address,” I’d order by confirmation time and a stable tie-breaker, then use `FirstOrDefault`.

The iterator above illustrates in-memory LINQ. For an `IQueryable` backed by a database, inspect the SQL your provider generates and its execution plan. The number of rows returned to C# tells you very little about the number the database read.

[The .NET implementation of Single](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Linq/src/System/Linq/Single.cs) · [SingleOrDefault overloads](https://learn.microsoft.com/en-us/dotnet/api/system.linq.enumerable.singleordefault)
