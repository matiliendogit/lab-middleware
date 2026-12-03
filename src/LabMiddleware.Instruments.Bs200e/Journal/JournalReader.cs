namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>Un registro leído del diario, con su posición.</summary>
public sealed record JournalEntry(JournalPosition Position, JournalRecord Record);

/// <summary>Lo leído de un archivo del diario. Las líneas ilegibles se cuentan, no se ocultan.</summary>
public sealed record JournalReadResult(IReadOnlyList<JournalEntry> Entries, int UnreadableLineCount);

/// <summary>
/// Lee un archivo del diario. Lo usan las pruebas y, desde H5, la recuperación al arrancar.
/// Se puede leer mientras el receptor sigue escribiendo.
/// </summary>
public static class JournalReader
{
    public static JournalReadResult Read(string filePath)
    {
        byte[] content = ReadWholeFile(filePath);

        var entries = new List<JournalEntry>();
        int unreadableLineCount = 0;
        int lineStart = 0;

        while (lineStart < content.Length)
        {
            int lineFeedIndex = Array.IndexOf(content, JournalFormat.LineFeed, lineStart);
            int lineEnd = lineFeedIndex >= 0 ? lineFeedIndex : content.Length;
            int lineLength = lineEnd - lineStart;

            if (lineLength > 0)
            {
                JournalRecord? record = JournalFormat.FromLine(content.AsSpan(lineStart, lineLength));
                if (record is null)
                {
                    unreadableLineCount++;
                }
                else
                {
                    entries.Add(new JournalEntry(new JournalPosition(filePath, lineStart), record));
                }
            }

            lineStart = lineEnd + 1;
        }

        return new JournalReadResult(entries, unreadableLineCount);
    }

    private static byte[] ReadWholeFile(string filePath)
    {
        // FileShare.ReadWrite: el receptor puede tener el archivo abierto para escribir.
        using var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var memory = new MemoryStream();
        file.CopyTo(memory);
        return memory.ToArray();
    }
}
