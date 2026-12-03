namespace LabMiddleware.Instruments.Bs200e.Framing;

/// <summary>
/// Separa los mensajes del BS-200E por su marco &lt;VT&gt; … &lt;FS&gt;&lt;CR&gt;, nunca por las lecturas de TCP (R5):
/// un mensaje puede llegar partido en varias lecturas y una lectura puede traer varios mensajes.
/// Se usa una instancia por conexión, porque guarda entre lecturas el mensaje que todavía no se cerró.
/// No lee ni escribe nada: recibe bytes y devuelve lo que se completó. Ningún byte se descarta.
/// </summary>
public sealed class MllpFrameSplitter
{
    private enum State
    {
        OutsideFrame,
        InsideMessage,
        AfterFileSeparator,
    }

    private readonly int _maxMessageSize;
    private readonly List<byte> _openMessage = new();
    private readonly List<byte> _bytesOutsideFrame = new();
    private State _state = State.OutsideFrame;

    /// <param name="maxMessageSize">
    /// Tamaño máximo de un mensaje, con su marco. Protege contra un marco que nunca se cierra (doc 04 §2.1).
    /// </param>
    public MllpFrameSplitter(int maxMessageSize)
    {
        if (maxMessageSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxMessageSize), maxMessageSize, "El tamaño máximo tiene que ser positivo.");
        }

        _maxMessageSize = maxMessageSize;
    }

    /// <summary>
    /// Procesa los bytes de una lectura y devuelve, en orden, los mensajes completos y los pedazos que se cerraron.
    /// </summary>
    public IReadOnlyList<MllpChunk> Append(ReadOnlySpan<byte> received)
    {
        var chunks = new List<MllpChunk>();

        foreach (byte value in received)
        {
            ProcessByte(value, chunks);
        }

        // Los bytes fuera de marco no se retienen hasta la próxima lectura: salen ya.
        EmitBytesOutsideFrame(chunks);

        return chunks;
    }

    /// <summary>
    /// Se llama cuando se cierra la conexión. Devuelve el mensaje que haya quedado abierto, como pedazo.
    /// </summary>
    public IReadOnlyList<MllpChunk> Finish()
    {
        var chunks = new List<MllpChunk>();

        EmitBytesOutsideFrame(chunks);

        if (_openMessage.Count > 0)
        {
            chunks.Add(TakeOpenMessage(MllpChunkKind.UnclosedAtEnd));
        }

        return chunks;
    }

    private void ProcessByte(byte value, List<MllpChunk> chunks)
    {
        switch (_state)
        {
            case State.OutsideFrame:
                ProcessOutsideFrame(value, chunks);
                break;
            case State.InsideMessage:
                ProcessInsideMessage(value, chunks);
                break;
            case State.AfterFileSeparator:
                ProcessAfterFileSeparator(value, chunks);
                break;
        }
    }

    private void ProcessOutsideFrame(byte value, List<MllpChunk> chunks)
    {
        if (value == MllpBytes.VerticalTab)
        {
            EmitBytesOutsideFrame(chunks);
            StartMessage();
            return;
        }

        _bytesOutsideFrame.Add(value);
    }

    private void ProcessInsideMessage(byte value, List<MllpChunk> chunks)
    {
        if (value == MllpBytes.VerticalTab)
        {
            // Doc 04 §2.1: un inicio dentro de un mensaje abierto corta el anterior, que se guarda como pedazo.
            chunks.Add(TakeOpenMessage(MllpChunkKind.CutByNewStart));
            StartMessage();
            return;
        }

        bool stillOpen = TryAddToOpenMessage(value, chunks);
        if (stillOpen && value == MllpBytes.FileSeparator)
        {
            _state = State.AfterFileSeparator;
        }
    }

    private void ProcessAfterFileSeparator(byte value, List<MllpChunk> chunks)
    {
        if (value == MllpBytes.CarriageReturn)
        {
            bool stillOpen = TryAddToOpenMessage(value, chunks);
            if (stillOpen)
            {
                chunks.Add(TakeOpenMessage(MllpChunkKind.Message));
            }

            return;
        }

        // Doc 04 §2.1: un <FS> sin <CR> atrás no cierra el mensaje; queda adentro y se sigue leyendo.
        _state = State.InsideMessage;
        ProcessInsideMessage(value, chunks);
    }

    private void StartMessage()
    {
        _openMessage.Add(MllpBytes.VerticalTab);
        _state = State.InsideMessage;
    }

    /// <summary>
    /// Agrega un byte al mensaje abierto. Si con eso supera el máximo, el mensaje sale como pedazo
    /// <see cref="MllpChunkKind.TooLarge"/> y devuelve <c>false</c>; lo que siga se trata como fuera de marco.
    /// </summary>
    private bool TryAddToOpenMessage(byte value, List<MllpChunk> chunks)
    {
        _openMessage.Add(value);

        if (_openMessage.Count <= _maxMessageSize)
        {
            return true;
        }

        chunks.Add(TakeOpenMessage(MllpChunkKind.TooLarge));
        return false;
    }

    private MllpChunk TakeOpenMessage(MllpChunkKind kind)
    {
        var chunk = new MllpChunk(kind, _openMessage.ToArray());

        _openMessage.Clear();
        _state = State.OutsideFrame;

        return chunk;
    }

    private void EmitBytesOutsideFrame(List<MllpChunk> chunks)
    {
        if (_bytesOutsideFrame.Count == 0)
        {
            return;
        }

        chunks.Add(new MllpChunk(MllpChunkKind.OutsideFrame, _bytesOutsideFrame.ToArray()));
        _bytesOutsideFrame.Clear();
    }
}
