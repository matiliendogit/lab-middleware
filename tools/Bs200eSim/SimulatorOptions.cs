using System.Globalization;

namespace Bs200eSim;

/// <summary>
/// Comando y opciones de la línea de comandos. Se leen a mano: son pocas y así no hace falta un paquete.
/// <example>Bs200eSim send archivo.bin --port 5151 --split 3</example>
/// </summary>
public sealed class SimulatorOptions
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 5150;

    private static readonly Dictionary<string, int> PositionalArgumentsByCommand = new()
    {
        ["send"] = 1,
        ["replay"] = 1,
        ["scenario"] = 1,
        ["anonymize"] = 2,
    };

    public string Command { get; private set; } = string.Empty;

    /// <summary>Archivos o nombres que siguen al comando, en orden.</summary>
    public List<string> Arguments { get; } = [];

    public string Host { get; private set; } = DefaultHost;

    public int Port { get; private set; } = DefaultPort;

    /// <summary>--split N: cada mensaje se manda en escrituras de N bytes.</summary>
    public int? SplitSize { get; private set; }

    /// <summary>--concat: todos los mensajes en una sola escritura.</summary>
    public bool Concatenate { get; private set; }

    /// <summary>--delay ms: pausa entre mensajes.</summary>
    public int DelayMilliseconds { get; private set; }

    /// <summary>--no-ack-wait lo apaga: manda sin esperar los ACK.</summary>
    public bool WaitForAcks { get; private set; } = true;

    /// <summary>--drop-after N: manda N mensajes y corta la conexión.</summary>
    public int? DropAfter { get; private set; }

    /// <summary>Lee los argumentos. Devuelve las opciones, o un mensaje de error para mostrar.</summary>
    public static (SimulatorOptions? Options, string? Error) Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return (null, "Falta el comando.");
        }

        var options = new SimulatorOptions { Command = args[0].ToLowerInvariant() };
        if (!PositionalArgumentsByCommand.ContainsKey(options.Command))
        {
            return (null, $"Comando desconocido: '{args[0]}'.");
        }

        string? error = options.ReadRest(args) ?? options.Validate();
        if (error is not null)
        {
            return (null, error);
        }

        return (options, null);
    }

    private string? ReadRest(string[] args)
    {
        for (int index = 1; index < args.Length; index++)
        {
            string argument = args[index];
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                Arguments.Add(argument);
                continue;
            }

            string? error = ReadOption(argument, args, ref index);
            if (error is not null)
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>Lee una opción. Las que llevan valor avanzan <paramref name="index"/> para saltear el valor.</summary>
    private string? ReadOption(string option, string[] args, ref int index)
    {
        switch (option)
        {
            case "--concat":
                Concatenate = true;
                return null;
            case "--no-ack-wait":
                WaitForAcks = false;
                return null;
            case "--host":
                if (index + 1 >= args.Length)
                {
                    return "Falta el valor de --host.";
                }

                Host = args[++index];
                return null;
            case "--port":
                return ReadNumber(option, args, ref index, minimum: 1, value => Port = value);
            case "--split":
                return ReadNumber(option, args, ref index, minimum: 1, value => SplitSize = value);
            case "--delay":
                return ReadNumber(option, args, ref index, minimum: 0, value => DelayMilliseconds = value);
            case "--drop-after":
                return ReadNumber(option, args, ref index, minimum: 1, value => DropAfter = value);
            default:
                return $"Opción desconocida: '{option}'.";
        }
    }

    private static string? ReadNumber(string option, string[] args, ref int index, int minimum, Action<int> assign)
    {
        if (index + 1 >= args.Length)
        {
            return $"Falta el valor de {option}.";
        }

        string text = args[++index];
        bool isNumber = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value);
        if (!isNumber || value < minimum)
        {
            return $"{option} tiene que ser un número entero de {minimum} en adelante: '{text}'.";
        }

        assign(value);
        return null;
    }

    private string? Validate()
    {
        int expectedArguments = PositionalArgumentsByCommand[Command];
        if (Arguments.Count != expectedArguments)
        {
            return $"'{Command}' necesita {expectedArguments} argumento(s) y recibió {Arguments.Count}.";
        }

        if (Concatenate && SplitSize is not null)
        {
            return "--concat y --split no se pueden usar juntos.";
        }

        return null;
    }
}
