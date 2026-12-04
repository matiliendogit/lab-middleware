namespace LabMiddleware.Instruments.Bs200e.Framing;

/// <summary>
/// Lo que devuelve <see cref="MllpFrameSplitter"/>: un mensaje completo, con su marco,
/// o un pedazo que no forma un mensaje. Los dos se guardan en el diario; solo el mensaje se responde.
/// </summary>
public sealed record MllpChunk(MllpChunkKind Kind, byte[] Bytes)
{
    public bool IsCompleteMessage => Kind == MllpChunkKind.Message;
}

public enum MllpChunkKind
{
    /// <summary>Mensaje completo, de &lt;VT&gt; a &lt;FS&gt;&lt;CR&gt; inclusive.</summary>
    Message,

    /// <summary>Bytes que llegaron fuera de un marco.</summary>
    OutsideFrame,

    /// <summary>Mensaje abierto que quedó cortado porque llegó otro &lt;VT&gt; antes del cierre.</summary>
    CutByNewStart,

    /// <summary>Mensaje abierto que superó el tamaño máximo sin cerrarse.</summary>
    TooLarge,

    /// <summary>Mensaje abierto que seguía sin cerrar cuando terminó la conexión.</summary>
    UnclosedAtEnd,
}
