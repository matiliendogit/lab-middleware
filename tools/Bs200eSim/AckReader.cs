using System.Net.Sockets;
using LabMiddleware.Instruments.Bs200e.Framing;

namespace Bs200eSim;

/// <summary>
/// Lee los ACK que responde el receptor, separados por el marco. Si llegan varios juntos,
/// guarda los que sobran para la próxima llamada.
/// </summary>
internal sealed class AckReader
{
    private const int MaxAckSize = 1024;
    private const int ReadBufferSize = 512;

    private readonly NetworkStream _stream;
    private readonly MllpFrameSplitter _splitter = new(MaxAckSize);
    private readonly Queue<byte[]> _pendingAcks = new();
    private readonly byte[] _buffer = new byte[ReadBufferSize];

    public AckReader(NetworkStream stream)
    {
        _stream = stream;
    }

    /// <summary>Devuelve el próximo ACK, o null si no llega a tiempo o si el receptor cerró la conexión.</summary>
    public async Task<byte[]?> ReadNextAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCancellation.CancelAfter(timeout);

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
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Venció el tiempo de espera del ACK: es un resultado, no un error.
            return null;
        }

        return _pendingAcks.Dequeue();
    }
}
