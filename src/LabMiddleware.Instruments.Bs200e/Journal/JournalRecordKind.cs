using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>
/// Qué guarda un registro del diario: un mensaje, un pedazo (doc 04 §2.1) o la apertura o el cierre
/// de una conexión (R3). Se guarda como texto, así que los nombres no se cambian.
/// </summary>
public enum JournalRecordKind
{
    Message,
    OutsideFrame,
    CutByNewStart,
    TooLarge,
    UnclosedAtEnd,
    ConnectionOpened,
    ConnectionClosed,
}

public static class JournalRecordKinds
{
    /// <summary>El tipo de registro de un pedazo que salió del separador de marco.</summary>
    public static JournalRecordKind FromChunk(MllpChunkKind chunkKind)
    {
        switch (chunkKind)
        {
            case MllpChunkKind.Message:
                return JournalRecordKind.Message;
            case MllpChunkKind.OutsideFrame:
                return JournalRecordKind.OutsideFrame;
            case MllpChunkKind.CutByNewStart:
                return JournalRecordKind.CutByNewStart;
            case MllpChunkKind.TooLarge:
                return JournalRecordKind.TooLarge;
            case MllpChunkKind.UnclosedAtEnd:
                return JournalRecordKind.UnclosedAtEnd;
            default:
                throw new ArgumentOutOfRangeException(nameof(chunkKind), chunkKind, "Tipo de pedazo desconocido.");
        }
    }

    public static bool IsConnectionEvent(JournalRecordKind kind)
    {
        return kind == JournalRecordKind.ConnectionOpened || kind == JournalRecordKind.ConnectionClosed;
    }
}
