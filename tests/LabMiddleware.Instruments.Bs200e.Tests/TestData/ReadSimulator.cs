using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Simula las lecturas de una conexión TCP: entrega los bytes al separador de a <c>readSize</c>
/// por vez y al final cierra la conexión.
/// </summary>
internal static class ReadSimulator
{
    /// <summary>Propuesta del doc 04 §2.1: 64 KB, más de 200 veces un mensaje real.</summary>
    public const int DefaultMaxMessageSize = 64 * 1024;

    public static List<MllpChunk> FeedInReadsOf(byte[] data, int readSize, int maxMessageSize = DefaultMaxMessageSize)
    {
        var splitter = new MllpFrameSplitter(maxMessageSize);
        var chunks = new List<MllpChunk>();

        for (int start = 0; start < data.Length; start += readSize)
        {
            int length = Math.Min(readSize, data.Length - start);
            chunks.AddRange(splitter.Append(data.AsSpan(start, length)));
        }

        chunks.AddRange(splitter.Finish());
        return chunks;
    }
}
