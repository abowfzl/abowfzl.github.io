---
title: "My faster file reader was skipping rows"
date: 2025-04-29 10:30:00 +0330
permalink: /writing/where-a-line-belongs/
categories: [Engineering]
tags: [CSharp, Concurrency, Files, Performance]
topic: "C# · Concurrency"
excerpt: "A benchmark, a missing line and a six-byte file. How I’d split a text file between workers without dropping a single record."
header:
  teaser: /assets/images/notes/split.jpg
---

There’s a comment in [ChunkIt](https://github.com/abowfzl/ChunkIt) that makes the benchmark below a little awkward. Just above the call that starts the parallel readers, I left myself a note: *it misses some lines in the data file*.

On the one-million-row sample, the mean time fell from about 926 ms to 643 ms. I’d love to know how much of that difference came from parallelism. I can’t tell you. I hadn’t established that both versions did the same work.

{% include plate.html src="chunk-benchmark.png" alt="BenchmarkDotNet results for one and multiple file readers. On sample_1M the means are 925.847 ms and 642.556 ms." caption="The original ChunkIt run. These are elapsed times, not evidence of a speedup." source="https://github.com/abowfzl/ChunkIt/tree/ea0eef46f42f7d6f789475586485e1497316f896" credit="Source and benchmark" %}

I’d start the investigation with a much smaller file. Six bytes will do.

## Put the cut exactly where it looks safe

Take three one-letter records, each followed by a line feed. Two readers get adjacent byte ranges. For the moment there’s no header.

```text
offset   0   1   2   3   4   5
byte     A  LF   B  LF   C  LF
```

Cut at byte 3 and the second reader starts on the line feed after B. It can discard that partial line and start at C. Now move the cut one byte to the left. The second reader starts **on B**. Discarding the first line now throws away a perfectly good record.

{% include split-lab.html %}

The old code did roughly this:

```csharp
stream.Seek(start, SeekOrigin.Begin);
if (start >= 0)
    reader.ReadLine();
```

In the first chunk, that call was supposed to skip a header. In every other chunk, it was supposed to discard a partial record. Those are two separate decisions. I’d read the header once and split only the data that follows it.

## Which reader owns B?

My rule is simple: **the reader that owns the first byte owns the whole record**. A range includes its start and excludes its end.

With a cut at 3, B begins at 2, so the first reader finishes B even though its terminator is outside the range. With a cut at 2, B belongs to the second reader. Here’s the useful detail: the second reader only has to look back one byte to find out.

{% include plate.html src="ownership.svg" alt="At cut 2, B belongs to the right reader. At cut 3, the left reader owns B and finishes the line across the boundary." caption="A worker may read beyond the cut to finish a record. It may not start a new one there." %}

For a seekable input with one record per line, the alignment step looks like this:

```csharp
file.Position = start;
if (start > 0) {
    file.Position = start - 1;
    if (file.ReadByte() != '\n')
        while (file.Position < file.Length &&
               file.ReadByte() != '\n') { }
}
```

When the previous byte is a line feed, reading it has already put us back at the start of the new record. Otherwise, we scan to the end of the record the previous reader owns. Only start another row while the current offset is below the exclusive end.

There’s a second trap in [my original reader](https://github.com/abowfzl/ChunkIt/blob/ea0eef46f42f7d6f789475586485e1497316f896/src/BajetCodeChallenge/Transactions/TransactionProcessor.cs). I checked the underlying stream’s position after calling `StreamReader.ReadLine()`. A buffered reader can pull in several lines at once. The stream can be at the end of a small file while the reader is still handing you the first row. Fixing the first-line rule alone won’t fix that.

## Try every possible split

[Download the C# example]({{ '/assets/examples/ChunkBoundaries.cs' | relative_url }}){: download="ChunkBoundaries.cs" }. Save it as `Program.cs` in a .NET 9 console project and run `dotnet run`. The reference reader works on bytes and decodes each complete row. It’s deliberately plain enough to debug.

For each input, the program tries every split from zero to the file length and compares the *ordered rows* with a sequential read. All nine fixtures passed, including consecutive empty lines, a row longer than 4 KB, a missing final newline and the word تهران split inside a UTF-8 character.

Why can we search for a single byte in UTF-8? A line feed is `0A`, which can’t be part of a multibyte character. This example accepts UTF-8 without a BOM and LF or CRLF endings. It does **not** parse CSV fields containing quoted newlines. In that case I’d use a record-aware parser and hand complete records to workers.

## The totals can still lie

ChunkIt also counts duplicates. Imagine a key appears once in worker A and once in worker B. Each worker drops counts of one before merging. How many duplicates reach the result? None.

| Key | Worker A | Worker B | Count after merging |
|:----|---------:|---------:|--------------------:|
| X | 1 | 1 | 2 |
| Y | 2 | 1 | 3 |
| Z | 1 | 0 | 1 |

Merge the counts first and filter the result afterward. For very high cardinality, those dictionaries can dominate memory. A bounded queue only limits rows in flight; it doesn’t limit the number of distinct keys.

If the parser is expensive and storage is already busy, I’d try one sequential reader feeding a bounded queue before adding more file handles. Then I’d benchmark both designs with the same input, checking row identity, sum and duplicate counts outside the timed section. That’s the comparison I wish I’d had next to the original screenshot.

*Further reading: [StreamReader.BaseStream](https://learn.microsoft.com/en-us/dotnet/api/system.io.streamreader.basestream) and [bounded channels in .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/channels).*
