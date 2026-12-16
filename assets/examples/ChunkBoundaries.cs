// Run with .NET 10: dotnet run --file ChunkBoundaries.cs
// For .NET 8 or 9, use this file as Program.cs in a console project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

var utf8 = new UTF8Encoding(false, true);
string[] fixtures = {
    "", "a", "A\nB\nC", "A\n\nB\n", "a\r\nb\r\n", "a\nتهران\nc",
    "\n", "A\nB\nC\n", "x\n" + new string('y', 4097) + "\nz"
};

foreach (string text in fixtures)
{
    byte[] bytes = utf8.GetBytes(text);
    var baseline = text.Split('\n').ToList();
    if (text.EndsWith('\n') || text.Length == 0)
        baseline.RemoveAt(baseline.Count - 1);
    var expected = baseline.Select((row, i) =>
        (i + 1 < baseline.Count || text.EndsWith('\n')) && row.EndsWith('\r')
            ? row[..^1] : row).ToArray();
    // Try every possible split, including zero and EOF.
    for (int cut = 0; cut <= bytes.Length; cut++)
    {
        using var left = new MemoryStream(bytes, writable: false);
        using var right = new MemoryStream(bytes, writable: false);
        var actual = ReadRange(left, 0, cut)
            .Concat(ReadRange(right, cut, bytes.Length));
        if (!actual.SequenceEqual(expected))
            throw new Exception($"Mismatch at byte {cut} of {bytes.Length}");
    }
}
Console.WriteLine($"All splits matched for {fixtures.Length} inputs.");

// Each reader owns records with a starting byte in [start, end).
// Contract: seekable, stable UTF-8 without a BOM; LF or CRLF; one record per line.
// This reference version favors clarity over speed. Use a separate stream per reader.
static IEnumerable<string> ReadRange(Stream file, long start, long end)
{
    if (start < 0 || start > end || end > file.Length)
        throw new ArgumentOutOfRangeException(nameof(start));
    if (start == end) yield break;

    file.Position = start;
    if (start > 0)
    {
        file.Position = start - 1;
        if (file.ReadByte() != '\n')
            while (file.Position < file.Length && file.ReadByte() != '\n') { }
    }

    var encoding = new UTF8Encoding(false, true);
    using var row = new MemoryStream();
    while (file.Position < end && file.Position < file.Length)
    {
        row.SetLength(0);
        int b;
        while ((b = file.ReadByte()) != -1 && b != '\n')
            row.WriteByte((byte)b);
        var buffer = row.GetBuffer();
        int n = checked((int)row.Length);
        if (b == '\n' && n > 0 && buffer[n - 1] == '\r') n--;
        yield return encoding.GetString(buffer, 0, n);
    }
}
