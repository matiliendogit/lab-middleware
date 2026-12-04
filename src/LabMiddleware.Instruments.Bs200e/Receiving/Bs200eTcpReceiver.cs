using System.Net;
using System.Net.Sockets;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;
using LabMiddleware.Instruments.Bs200e.Framing;
using LabMiddleware.Instruments.Bs200e.Journal;
using Microsoft.Extensions.Logging;

namespace LabMiddleware.Instruments.Bs200e.Receiving;

/// <summary>
/// Receptor TCP del BS-200E. El equipo se conecta como cliente (doc 04 §1). Por cada mensaje:
/// primero lo guarda en el diario con escritura forzada, después responde el ACK, y nada más (R8, R11, R12).
/// La base y la web nunca están en este camino.
/// </summary>
public sealed class Bs200eTcpReceiver : IDisposable
{
    public const string DeviceName = "BS-200E";

    private const int ReadBufferSize = 4096;

    // Keepalive de TCP solo para detectar conexiones muertas (doc 04 §1), nunca para cerrar por silencio (R2):
    // si la conexión no tiene tráfico por 5 minutos, Windows pregunta cada 30 s si el otro lado sigue ahí.
    private const int KeepAliveIdleSeconds = 300;
    private const int KeepAliveIntervalSeconds = 30;

    private readonly Bs200eReceiverOptions _options;
    private readonly HashSet<IPAddress> _allowedAddresses;
    private readonly MessageJournal _journal;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<Bs200eTcpReceiver> _logger;

    private readonly Lock _connectionLock = new();
    private CancellationTokenSource? _currentConnection;
    private TcpListener? _listener;

    public Bs200eTcpReceiver(Bs200eReceiverOptions options, TimeProvider timeProvider, ILogger<Bs200eTcpReceiver> logger)
    {
        List<string> errors = options.FindErrors();
        if (errors.Count > 0)
        {
            throw new ArgumentException("Configuración del receptor inválida: " + string.Join(" ", errors), nameof(options));
        }

        _options = options;
        _allowedAddresses = options.AllowedAddresses.Select(IPAddress.Parse).ToHashSet();
        _timeProvider = timeProvider;
        _logger = logger;

        _journal = new MessageJournal(options.ResolveJournalFolder(), DeviceName);
    }

    /// <summary>Puerto en el que quedó escuchando. Sirve cuando se configuró 0 (pruebas).</summary>
    public int Port => ((IPEndPoint)GetStartedListener().LocalEndpoint).Port;

    /// <summary>Abre el puerto. Si está ocupado (por ejemplo, ReceptorLis sigue andando), tira la excepción.</summary>
    public void Start()
    {
        // El constructor ya validó que ListenPort tiene valor.
        _listener = new TcpListener(IPAddress.Parse(_options.ListenAddress), _options.ListenPort.GetValueOrDefault());
        _listener.Start();

        _logger.LogInformation(
            "Receptor {Device} escuchando en {Address}:{Port}. Diario en {JournalFolder}.",
            DeviceName, _options.ListenAddress, Port, _journal.DeviceFolder);
    }

    /// <summary>
    /// Acepta conexiones hasta que se cancela. Cada conexión se atiende por separado. Al detenerse espera que
    /// las conexiones terminen de guardar lo pendiente y su cierre en el diario.
    /// </summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        TcpListener listener = GetStartedListener();
        var connectionTasks = new List<Task>();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(stoppingToken);

                // No se espera acá: cada conexión corre sola. HandleClientAsync atrapa y registra sus propios errores.
                connectionTasks.RemoveAll(task => task.IsCompleted);
                connectionTasks.Add(HandleClientAsync(client, stoppingToken));
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Receptor {Device} detenido.", DeviceName);
        }
        finally
        {
            listener.Stop();
            await Task.WhenAll(connectionTasks);
        }
    }

    public void Dispose()
    {
        _listener?.Stop();
        _journal.Dispose();
    }

    /// <summary>
    /// Atiende una conexión de punta a punta. Como nadie espera esta tarea, cualquier error
    /// inesperado se registra acá: no puede perderse en silencio ni tirar abajo al receptor.
    /// </summary>
    private async Task HandleClientAsync(TcpClient client, CancellationToken stoppingToken)
    {
        try
        {
            await AttendConnectionAsync(client, stoppingToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Error inesperado atendiendo una conexión del {Device}.", DeviceName);
        }
    }

    private async Task AttendConnectionAsync(TcpClient client, CancellationToken stoppingToken)
    {
        using (client)
        {
            var remote = (IPEndPoint)client.Client.RemoteEndPoint!;
            IPAddress remoteAddress = NormalizeAddress(remote.Address);

            if (!IsAllowed(remoteAddress))
            {
                // R1: una conexión de otra IP se cierra en el acto y se registra.
                _logger.LogWarning("Conexión rechazada desde {Address}:{Port}: IP no autorizada.", remoteAddress, remote.Port);
                return;
            }

            var connection = new ConnectionInfo(Guid.NewGuid(), remoteAddress.ToString(), remote.Port);
            using var connectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            ReplacePreviousConnection(connectionCancellation);
            ConfigureKeepAlive(client.Client);

            // R3: la apertura y el cierre quedan en el diario, y de ahí llegan a la base por la ingesta.
            _logger.LogInformation(
                "Conexión {ConnectionId} abierta desde {Address}:{Port}.",
                connection.Id, connection.Address, connection.Port);
            await SaveConnectionEventAsync(connection, JournalRecordKind.ConnectionOpened, closeReason: null);

            string closeReason = await ReceiveUntilClosedAsync(client.GetStream(), connection, stoppingToken, connectionCancellation.Token);

            ForgetConnection(connectionCancellation);

            _logger.LogInformation("Conexión {ConnectionId} cerrada: {Reason}.", connection.Id, closeReason);
            await SaveConnectionEventAsync(connection, JournalRecordKind.ConnectionClosed, closeReason);
        }
    }

    /// <summary>
    /// Lee hasta que la conexión se cierra y devuelve el motivo. Lo que quedó a medio llegar
    /// se guarda igual en el diario: ningún byte se descarta (doc 04 §2.1).
    /// </summary>
    private async Task<string> ReceiveUntilClosedAsync(
        NetworkStream stream, ConnectionInfo connection, CancellationToken stoppingToken, CancellationToken connectionToken)
    {
        var splitter = new MllpFrameSplitter(_options.MaxMessageSize);
        byte[] buffer = new byte[ReadBufferSize];
        string closeReason;

        try
        {
            while (true)
            {
                // Sin tiempo de espera: una conexión sin tráfico durante horas es normal (R2).
                int bytesRead = await stream.ReadAsync(buffer, connectionToken);
                if (bytesRead == 0)
                {
                    closeReason = "cierre remoto";
                    break;
                }

                IReadOnlyList<MllpChunk> chunks = splitter.Append(buffer.AsSpan(0, bytesRead));
                await ProcessChunksAsync(chunks, connection, stream, connectionToken);
            }
        }
        catch (OperationCanceledException)
        {
            closeReason = stoppingToken.IsCancellationRequested ? "apagado del servicio" : "reemplazada por una conexión nueva";
        }
        catch (IOException exception)
        {
            closeReason = "error: " + exception.Message;
        }

        // La conexión ya no sirve para responder: solo se guarda lo pendiente.
        await ProcessChunksAsync(splitter.Finish(), connection, null, CancellationToken.None);
        return closeReason;
    }

    private async Task ProcessChunksAsync(
        IReadOnlyList<MllpChunk> chunks, ConnectionInfo connection, NetworkStream? stream, CancellationToken cancellationToken)
    {
        foreach (MllpChunk chunk in chunks)
        {
            await ProcessChunkAsync(chunk, connection, stream, cancellationToken);
        }
    }

    /// <summary>
    /// Primero se arma el ACK, después se guarda el pedazo con su ACK en el diario y recién entonces se manda
    /// (decisión de MATI, 03/12). Si el diario falla, no hay ACK (R12). <paramref name="stream"/> es null cuando
    /// la conexión ya se cerró: se guarda lo pendiente sin responder.
    /// </summary>
    private async Task ProcessChunkAsync(
        MllpChunk chunk, ConnectionInfo connection, NetworkStream? stream, CancellationToken cancellationToken)
    {
        DateTimeOffset receivedAt = _timeProvider.GetLocalNow();
        byte[]? ack = stream is null ? null : BuildAckOrNull(chunk, receivedAt, connection);

        var record = new JournalRecord(
            receivedAt,
            connection.Id,
            connection.Address,
            connection.Port,
            JournalRecordKinds.FromChunk(chunk.Kind),
            chunk.Bytes,
            ack);

        bool isSaved = await TrySaveToJournalAsync(record, connection);
        if (!isSaved || ack is null || stream is null)
        {
            return;
        }

        // R13: el ACK completo, con su marco, en una sola escritura.
        await stream.WriteAsync(ack, cancellationToken);
    }

    /// <summary>El ACK que corresponde, con la hora de llegada; null si no se responde (R10). Registra por qué.</summary>
    private byte[]? BuildAckOrNull(MllpChunk chunk, DateTimeOffset receivedAt, ConnectionInfo connection)
    {
        if (!chunk.IsCompleteMessage)
        {
            _logger.LogWarning(
                "Conexión {ConnectionId}: {Length} bytes recibidos como pedazo ({Kind}), sin ACK.",
                connection.Id, chunk.Bytes.Length, chunk.Kind);
            return null;
        }

        if (!MshHeader.TryRead(chunk.Bytes, out MshHeader? header) || !header.ShouldAcknowledge)
        {
            // R10: solo se responde a ORU^R01 con número de mensaje. Queda guardado para revisión.
            _logger.LogWarning(
                "Conexión {ConnectionId}: mensaje sin ACK (tipo '{MessageType}', número '{ControlId}').",
                connection.Id, header?.MessageType, header?.MessageControlId);
            return null;
        }

        return AckBuilder.Build(header, receivedAt.DateTime);
    }

    /// <summary>
    /// Guarda la apertura o el cierre de una conexión. Si el diario falla, se registra y la conexión sigue:
    /// lo que no puede pasar es confirmar un mensaje sin guardarlo, y eso lo cuida <see cref="ProcessChunkAsync"/>.
    /// </summary>
    private async Task SaveConnectionEventAsync(ConnectionInfo connection, JournalRecordKind kind, string? closeReason)
    {
        var record = new JournalRecord(
            _timeProvider.GetLocalNow(),
            connection.Id,
            connection.Address,
            connection.Port,
            kind,
            Bytes: [],
            Ack: null,
            CloseReason: closeReason);

        await TrySaveToJournalAsync(record, connection);
    }

    private async Task<bool> TrySaveToJournalAsync(JournalRecord record, ConnectionInfo connection)
    {
        try
        {
            // Sin cancelación: una escritura a medias dejaría una línea cortada en el diario.
            await _journal.AppendAsync(record, CancellationToken.None);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // R12: no se confirma nunca un mensaje cuyos bytes no quedaron guardados.
            _logger.LogError(
                exception,
                "Conexión {ConnectionId}: no se pudo escribir el diario. Registro {Kind} de {Length} bytes sin guardar y sin ACK.",
                connection.Id, record.Kind, record.Bytes.Length);
            return false;
        }
    }

    private bool IsAllowed(IPAddress address)
    {
        return _allowedAddresses.Contains(address);
    }

    /// <summary>
    /// Doc 04 §1 (R3): si el equipo abre una conexión nueva con otra abierta, se queda la nueva y
    /// la vieja se cierra con motivo "reemplazada".
    /// </summary>
    private void ReplacePreviousConnection(CancellationTokenSource newConnection)
    {
        lock (_connectionLock)
        {
            _currentConnection?.Cancel();
            _currentConnection = newConnection;
        }
    }

    private void ForgetConnection(CancellationTokenSource connection)
    {
        lock (_connectionLock)
        {
            if (_currentConnection == connection)
            {
                _currentConnection = null;
            }
        }
    }

    private static void ConfigureKeepAlive(Socket socket)
    {
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, KeepAliveIdleSeconds);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, KeepAliveIntervalSeconds);
    }

    /// <summary>Una IPv4 que llega escrita como IPv6 (::ffff:172.16.0.113) se compara como IPv4.</summary>
    private static IPAddress NormalizeAddress(IPAddress address)
    {
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }

    private TcpListener GetStartedListener()
    {
        return _listener ?? throw new InvalidOperationException("Primero hay que llamar a Start().");
    }

    private sealed record ConnectionInfo(Guid Id, string Address, int Port);
}
