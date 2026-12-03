namespace LabMiddleware.Application.Ingestion;

/// <summary>
/// Guarda lo recibido en la capa inmutable (doc 03 §3). Es el acceso a datos que necesita la ingesta:
/// la implementación real está en Persistence y las pruebas pueden usar una en memoria.
/// Todas las operaciones se pueden repetir sin efecto: al arrancar se vuelve a recorrer el diario (doc 02 §4).
/// </summary>
public interface IReceivedMessageStore
{
    /// <summary>
    /// Guarda el mensaje con sus resultados, todo junto. Devuelve false si ese equipo, archivo y posición
    /// ya estaban guardados: en ese caso no hace nada.
    /// </summary>
    Task<bool> SaveMessageAsync(ReceivedMessage message, CancellationToken cancellationToken);

    /// <summary>
    /// Registra una conexión abierta. Otra conexión del mismo equipo abierta antes y que siga abierta se da por
    /// cerrada "sin cierre registrado": el receptor atiende una sola por vez, así que quedó así por un corte.
    /// </summary>
    Task SaveConnectionOpenedAsync(ConnectionEvent opened, CancellationToken cancellationToken);

    /// <summary>Registra el cierre de una conexión, con su motivo. Pisa un "sin cierre registrado".</summary>
    Task SaveConnectionClosedAsync(ConnectionEvent closed, CancellationToken cancellationToken);
}
