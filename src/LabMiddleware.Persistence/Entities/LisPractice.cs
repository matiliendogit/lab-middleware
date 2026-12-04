using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Persistence.Entities;

/// <summary>Una práctica del LIS, como figura en el PDF del protocolo (doc 03 <c>practica_lis</c>; doc 05 §5).</summary>
public sealed class LisPractice
{
    /// <summary>Clave. Texto exacto: 05 y 001 tienen ceros a la izquierda.</summary>
    public required string Code { get; set; }

    /// <summary>Solo para mostrar: el cruce va por código.</summary>
    public required string Name { get; set; }

    public PracticeKind Kind { get; set; }

    public bool Active { get; set; }
}
