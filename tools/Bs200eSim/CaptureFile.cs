using LabMiddleware.Instruments.Bs200e.Framing;
using LabMiddleware.Instruments.Bs200e.Receiving;

namespace Bs200eSim;

/// <summary>
/// Un archivo de mensajes (mock, fixture o crudo de ReceptorLis), separado por el marco con el mismo
/// separador que usa el receptor. Los bytes fuera de marco no se mandan, pero se cuentan.
/// </summary>
public sealed record CaptureFile(IReadOnlyList<byte[]> Messages, int BytesOutsideFrames)
{
    public static CaptureFile Read(string path)
    {
        return Split(File.ReadAllBytes(path));
    }

    public static CaptureFile Split(byte[] content)
    {
        var splitter = new MllpFrameSplitter(Bs200eReceiverOptions.DefaultMaxMessageSize);
        var chunks = new List<MllpChunk>();
        chunks.AddRange(splitter.Append(content));
        chunks.AddRange(splitter.Finish());

        var messages = new List<byte[]>();
        int bytesOutsideFrames = 0;
        foreach (MllpChunk chunk in chunks)
        {
            if (chunk.IsCompleteMessage)
            {
                messages.Add(chunk.Bytes);
            }
            else
            {
                bytesOutsideFrames += chunk.Bytes.Length;
            }
        }

        return new CaptureFile(messages, bytesOutsideFrames);
    }
}
