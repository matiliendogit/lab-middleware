using System.Net;

namespace LabMiddleware.Persistence.Entities;

/// <summary>Una conexión TCP del equipo, de la apertura al cierre (R3; doc 03, <c>conexion</c>).</summary>
public sealed class DeviceConnection
{
    /// <summary>El mismo id de conexión que usa el diario.</summary>
    public Guid Id { get; set; }

    public int DeviceId { get; set; }

    public required IPAddress RemoteAddress { get; set; }

    public int RemotePort { get; set; }

    public DateTimeOffset OpenedAt { get; set; }

    /// <summary>Null mientras está abierta. Es una de las dos columnas que el rol de aplicación puede cambiar.</summary>
    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>Cierre remoto, reemplazada, apagado del servicio, error o sin cierre registrado (doc 04 §1).</summary>
    public string? CloseReason { get; set; }
}
