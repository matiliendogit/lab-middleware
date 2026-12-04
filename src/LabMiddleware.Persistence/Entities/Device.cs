namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un equipo conectado al middleware (doc 03, <c>equipo</c>). El puerto y las IP autorizadas no van acá:
/// dependen de la PC y están en appsettings (D29).
/// </summary>
public sealed class Device
{
    /// <summary>El BS-200E es el 1. Se asigna a mano, no lo genera la base.</summary>
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Qué adaptador lo atiende, por ejemplo "Bs200e".</summary>
    public required string Adapter { get; set; }

    public bool Active { get; set; }
}
