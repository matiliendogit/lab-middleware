using System.Net.Sockets;
using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Lee los ACK que manda el receptor, como lo haría el equipo. Varios ACK pueden llegar en una
/// sola lectura, por eso guarda los que sobran para la próxima llamada.
/// </summary>
internal sealed class AckReader
{
    private const int MaxAckSize = 1024;

    private readonly NetworkStream _stream;
    private readonly MllpFrameSplitter _splitter = new(MaxAckSize);
    private readonly Queue<byte[]> _pendingAcks = new();
    private readonly byte[] _buffer = new byte[256];

    public AckReader(NetworkStream stream)
    {
        _stream = stream;
    }

    /// <summary>Devuelve el próximo ACK, o null si no llega a tiempo o si el receptor cerró la conexión.</summary>
    public async Task<byte[]?> ReadNextAsync(TimeSpan timeout)
    {
        using var timeoutCancellation = new CancellationTokenSource(timeout);

        try
        {
            while (_pendingAcks.Count == 0)
            {
                int bytesRead = await _stream.ReadAsync(_buffer, timeoutCancellation.Token);
                if (bytesRead == 0)
                {
                    return null;
                }

                foreach (MllpChunk chunk in _splitter.Append(_buffer.AsSpan(0, bytesRead)))
                {
                    if (chunk.IsCompleteMessage)
                    {
                        _pendingAcks.Enqueue(chunk.Bytes);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        return _pendingAcks.Dequeue();
    }

    /// <summary>Verdadero si el receptor cerró la conexión antes de que venza el tiempo.</summary>
    public static async Task<bool> IsClosedByReceiverAsync(NetworkStream stream, TimeSpan timeout)
    {
        using var timeoutCancellation = new CancellationTokenSource(timeout);
        byte[] buffer = new byte[16];

        try
        {
            int bytesRead = await stream.ReadAsync(buffer, timeoutCancellation.Token);
            return bytesRead == 0;
        }
        catch (IOException)
        {
            // Conexión cortada del otro lado: también es un cierre.
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
