namespace LabMiddleware.Instruments.Bs200e.Framing;

/// <summary>
/// Bytes del marco MLLP con el que el BS-200E envuelve cada mensaje: &lt;VT&gt; … &lt;FS&gt;&lt;CR&gt; (base §4).
/// </summary>
public static class MllpBytes
{
    /// <summary>&lt;VT&gt;: inicio de mensaje.</summary>
    public const byte VerticalTab = 0x0B;

    /// <summary>&lt;FS&gt;: fin de mensaje, siempre seguido de <see cref="CarriageReturn"/>.</summary>
    public const byte FileSeparator = 0x1C;

    /// <summary>&lt;CR&gt;: fin de segmento, y también el último byte del marco.</summary>
    public const byte CarriageReturn = 0x0D;
}
