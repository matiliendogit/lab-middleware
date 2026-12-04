using System.Diagnostics;
using System.Net.Sockets;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;

namespace Bs200eSim;

/// <summary>Lo que pasó con un mensaje enviado. Nunca guarda el contenido: solo número, tamaño y tiempos.</summary>
public sealed record SentMessage(int Number, string ControlId, int Size, bool AckReceived, double? LatencyMilliseconds);

public sealed record SendReport(IReadOnlyList<SentMessage> Messages)
{
    public int AckCount => Messages.Count(message => message.AckReceived);
}

/// <summary>
/// Se conecta al receptor como lo haría el BS-200E y manda mensajes según las opciones
/// (partidos, pegados, con pausas, sin esperar ACK o cortando la conexión).
/// </summary>
public sealed class MessageSender
{
    // Como el equipo: "Lím tiem espe respu" = 5 (doc 09 §3.4).
    private static readonly TimeSpan AckTimeout = TimeSpan.FromSeconds(5);

    private readonly SimulatorOptions _options;

    public MessageSender(SimulatorOptions options)
    {
        _options = options;
    }

    public async Task<SendReport> SendAsync(IReadOnlyList<byte[]> messages, CancellationToken cancellationToken)
    {
        IReadOnlyList<byte[]> messagesToSend = ApplyDropAfter(messages);

        using var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync(_options.Host, _options.Port, cancellationToken);
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);

        SendReport report = _options.Concatenate
            ? await SendConcatenatedAsync(messagesToSend, stream, acks, cancellationToken)
            : await SendOneByOneAsync(messagesToSend, stream, acks, cancellationToken);

        // Con --drop-after se corta de golpe al salir del using: eso es lo que se quiere probar.
        if (_options.DropAfter is null)
        {
            await CloseInOrderAsync(client.Client, stream, cancellationToken);
        }

        return report;
    }

    /// <summary>
    /// Cierra sin perder nada: avisa al receptor que no hay más datos y lee lo que falte hasta que él cierre.
    /// Si se cerrara con ACK sin leer, Windows corta la conexión con un reset y el receptor podría perder
    /// mensajes que todavía no procesó (pasa con --no-ack-wait).
    /// </summary>
    private static async Task CloseInOrderAsync(Socket socket, NetworkStream stream, CancellationToken cancellationToken)
    {
        socket.Shutdown(SocketShutdown.Send);

        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCancellation.CancelAfter(AckTimeout);
        byte[] buffer = new byte[512];

        try
        {
            while (await stream.ReadAsync(buffer, timeoutCancellation.Token) > 0)
            {
                // Se descartan los ACK que quedaron: con --no-ack-wait no se cuentan.
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // El receptor no cerró a tiempo: se cierra igual, ya no queda nada por mandar.
        }
    }

    private IReadOnlyList<byte[]> ApplyDropAfter(IReadOnlyList<byte[]> messages)
    {
        if (_options.DropAfter is null)
        {
            return messages;
        }

        return messages.Take(_options.DropAfter.Value).ToList();
    }

    private async Task<SendReport> SendOneByOneAsync(
        IReadOnlyList<byte[]> messages, NetworkStream stream, AckReader acks, CancellationToken cancellationToken)
    {
        var report = new List<SentMessage>();

        for (int index = 0; index < messages.Count; index++)
        {
            byte[] message = messages[index];
            Stopwatch stopwatch = Stopwatch.StartNew();

            await WriteMessageAsync(message, stream, cancellationToken);
            SentMessage sent = await WaitForAckAsync(index + 1, message, stopwatch, acks, cancellationToken);
            report.Add(sent);

            if (_options.DelayMilliseconds > 0)
            {
                await Task.Delay(_options.DelayMilliseconds, cancellationToken);
            }
        }

        return new SendReport(report);
    }

    /// <summary>Todos los mensajes en una sola escritura; la latencia de cada uno se mide desde esa escritura.</summary>
    private async Task<SendReport> SendConcatenatedAsync(
        IReadOnlyList<byte[]> messages, NetworkStream stream, AckReader acks, CancellationToken cancellationToken)
    {
        byte[] allMessages = messages.SelectMany(message => message).ToArray();
        Stopwatch stopwatch = Stopwatch.StartNew();
        await stream.WriteAsync(allMessages, cancellationToken);

        var report = new List<SentMessage>();
        for (int index = 0; index < messages.Count; index++)
        {
            report.Add(await WaitForAckAsync(index + 1, messages[index], stopwatch, acks, cancellationToken));
        }

        return new SendReport(report);
    }

    /// <summary>Con --split N, el mensaje sale en escrituras de N bytes, como si llegara partido.</summary>
    private async Task WriteMessageAsync(byte[] message, NetworkStream stream, CancellationToken cancellationToken)
    {
        int pieceSize = _options.SplitSize ?? message.Length;

        for (int start = 0; start < message.Length; start += pieceSize)
        {
            int length = Math.Min(pieceSize, message.Length - start);
            await stream.WriteAsync(message.AsMemory(start, length), cancellationToken);
        }
    }

    private async Task<SentMessage> WaitForAckAsync(
        int number, byte[] message, Stopwatch stopwatch, AckReader acks, CancellationToken cancellationToken)
    {
        string controlId = ReadControlId(message);
        if (!_options.WaitForAcks)
        {
            return new SentMessage(number, controlId, message.Length, AckReceived: false, LatencyMilliseconds: null);
        }

        byte[]? ack = await acks.ReadNextAsync(AckTimeout, cancellationToken);
        double? latency = ack is null ? null : stopwatch.Elapsed.TotalMilliseconds;

        return new SentMessage(number, controlId, message.Length, AckReceived: ack is not null, latency);
    }

    private static string ReadControlId(byte[] message)
    {
        if (MshHeader.TryRead(message, out MshHeader? header))
        {
            return header.MessageControlId;
        }

        return "?";
    }
}
