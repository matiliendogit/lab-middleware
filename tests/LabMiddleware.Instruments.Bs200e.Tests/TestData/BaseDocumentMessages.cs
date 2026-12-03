using System.Text;

namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Mensajes copiados del texto de la base (docs/base_recepcion_BS-200E.md), que sí está en el repositorio.
/// Permiten probar el ACK sin datos-locales/.
/// </summary>
internal static class BaseDocumentMessages
{
    /// <summary>Base §7: MSH del mensaje de control de calidad del 5/11 (albúmina, MSH-16 = 2).</summary>
    public const string ControlMsh = @"MSH|^~\&|Mindray|BS-200E|||20261105074413||ORU^R01|1|P|2.3.1||||2||ASCII|||";

    /// <summary>Base §7: OBR del mismo mensaje de control.</summary>
    public const string ControlObr = "OBR|1|86|ALB|Mindray^BS-200E||20261105072638|||||||QUIANTINORM|16M170|20270427000000||M|2.580000|0.130000|2.712779|g/dL|||||||||||||||||||||||||||";

    /// <summary>Base §5: MSH del ACK que se envió para el mensaje 1 del 28/11.</summary>
    public const string AckForMessage1Msh = @"MSH|^~\&|||Mindray|BS-200E|20261128204726||ACK^R01|1|P|2.3.1||||0||ASCII|||";

    /// <summary>Base §5: MSA del mismo ACK.</summary>
    public const string AckForMessage1Msa = "MSA|AA|1|Message accepted|||0|";

    public static byte[] ControlMessage => Frame(ControlMsh, ControlObr);

    public static byte[] AckForMessage1 => Frame(AckForMessage1Msh, AckForMessage1Msa);

    /// <summary>Envuelve los segmentos en el marco del equipo: &lt;VT&gt;, cada segmento con su &lt;CR&gt;, y &lt;FS&gt;&lt;CR&gt;.</summary>
    public static byte[] Frame(params string[] segments)
    {
        var bytes = new List<byte>();
        bytes.Add(FramedMessageReader.VerticalTab);

        foreach (string segment in segments)
        {
            bytes.AddRange(Encoding.Latin1.GetBytes(segment));
            bytes.Add(FramedMessageReader.CarriageReturn);
        }

        bytes.Add(FramedMessageReader.FileSeparator);
        bytes.Add(FramedMessageReader.CarriageReturn);

        return bytes.ToArray();
    }
}
