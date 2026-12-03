namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>Un registro leído del diario, con su posición.</summary>
public sealed record JournalEntry(JournalPosition Position, JournalRecord Record);

/// <summary>Lo leído de un archivo del diario. Las líneas ilegibles se cuentan, no se ocultan.</summary>
/// <param name="NextOffset">Dónde empezar la próxima lectura: justo después de la última línea completa.</param>
public sealed record JournalReadResult(IReadOnlyList<JournalEntry> Entries, int UnreadableLineCount, long NextOffset);

/// <summary>
/// Lee un archivo del diario. Lo usan la ingesta y las pruebas. Se puede leer mientras el receptor sigue escribiendo.
/// </summary>
public static class JournalReader
{
    public static JournalReadResult Read(string filePath)
    {
        return ReadFrom(filePath, 0);
    }

    /// <summary>
    /// Lee las líneas completas (terminadas en salto de línea) desde <paramref name="offset"/>. Una última línea sin
    /// terminar no se lee ni se cuenta: el receptor la puede estar escribiendo, así que queda para la próxima lectura.
    /// </summary>
    public static JournalReadResult ReadFrom(string filePath, long offset)
    {
        byte[] content = ReadFileFrom(filePath, offset);

        var entries = new List<JournalEntry>();
        int unreadableLineCount = 0;
        int lineStart = 0;

        while (lineStart < content.Length)
        {
            int lineFeedIndex = Array.IndexOf(content, JournalFormat.LineFeed, lineStart);
            if (lineFeedIndex < 0)
            {
                break;
            }

            int lineLength = lineFeedIndex - lineStart;
            if (lineLength > 0)
            {
                JournalRecord? record = JournalFormat.FromLine(content.AsSpan(lineStart, lineLength));
                if (record is null)
                {
                    unreadableLineCount++;
                }
                else
                {
                    entries.Add(new JournalEntry(new JournalPosition(filePath, offset + lineStart), record));
                }
            }

            lineStart = lineFeedIndex + 1;
        }

        return new JournalReadResult(entries, unreadableLineCount, offset + lineStart);
    }

    private static byte[] ReadFileFrom(string filePath, long offset)
    {
        // FileShare.ReadWrite: el receptor puede tener el archivo abierto para escribir.
        using var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        file.Seek(offset, SeekOrigin.Begin);

        using var memory = new MemoryStream();
        file.CopyTo(memory);
        return memory.ToArray();
    }
}
