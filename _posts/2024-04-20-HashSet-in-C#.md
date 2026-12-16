---
title: "What counts as a duplicate in a C# HashSet?"
categories: [CSharp]
tags: [CSharp-Generic-HashSet, CSharp]
topic: "C# · Collections"
last_modified_at: 2026-12-16 10:00:00 +0330
excerpt: "A seller sends four product codes in a spreadsheet. How many different products should the importer see?"
header:
  teaser: /assets/images/notes/set.jpg
---

A seller sends me four product codes: `A17`, `a17`, ` A17 ` and `B09`. How many products are in the file?

A default `HashSet<string>` says four. The seller says two. Before I touch the importer, I’d ask whoever owns the catalogue whether case is significant and whether spaces at the edges are ever intentional.

Suppose the answers are no and no. Now I can write down exactly what I mean by “the same code.”

```csharp
var codes = new[] { "A17", "a17", " A17 ", "B09" };
var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
var accepted = new List<string>();

foreach (var raw in codes)
{
    var code = raw.Trim();
    if (code.Length == 0) continue;
    if (seen.Add(code)) accepted.Add(code);
}

Console.WriteLine(string.Join(", ", accepted)); // A17, B09
```

{% include plate.html src="set-example.svg" alt="After trimming, A17, a17 and A17 are equal under OrdinalIgnoreCase. Only A17 and B09 are added." caption="Trimming changes the input. The comparer decides whether two trimmed values are equal." %}

## Why keep the list?

`Add` tells me whether the set changed, so I don’t need a separate `Contains` call. The list preserves the first spelling I saw and the order in which the codes arrived. I wouldn’t make a file format depend on the enumeration order of a hash set.

A hash lookup usually takes constant time with a good hash distribution. A list has to scan until it finds a match. If I only had four rows, I’d pick the set for the rule it expresses, not for the speed.

## Which rows should I report?

If the goal is to warn the seller about repeated codes, another set comes in handy. Start with an empty `seen` set and add a code to `repeated` when `seen.Add(code)` returns false. Use the same comparer for both sets. The third spelling of A17 won’t generate a second warning.

If the seller needs row numbers, a dictionary from code to first row is a better fit. “Row 19 repeats row 4” is a lot more useful than “Duplicate product.”

There’s a limit to what any of these collections can promise. A second importer can run at the same time with its own empty set. If two rows must never coexist in storage, enforce the same rule there too, including the case and whitespace policy.

[HashSet.Add in .NET](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.hashset-1.add) · [Choosing a string comparison](https://learn.microsoft.com/en-us/dotnet/standard/base-types/best-practices-strings)
