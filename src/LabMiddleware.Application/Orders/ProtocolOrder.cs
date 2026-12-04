namespace LabMiddleware.Application.Orders;

/// <summary>
/// El pedido normalizado (doc 02 §3.2): lo que pide un protocolo, venga de donde venga (hoy, un PDF del LIS).
/// Las prácticas van tal como figuran; la expansión de los paneles la hace el núcleo con el catálogo (doc 05 §9).
/// Nunca lleva el DNI ni el saldo (decisión de MATI, 03/12).
/// </summary>
/// <param name="ProtocolNumber">Número de protocolo, solo dígitos, como texto.</param>
/// <param name="Date">Fecha del protocolo. Puede ser anterior al día en que se procesa la muestra (doc 05 §2.2).</param>
/// <param name="TimeText">Hora tal como figura (7:53AM), sin convertir: no se sabe qué hora es (doc 05 §2.2).</param>
/// <param name="FreeTextLines">Renglón libre (ubicación u observación), uno o varios. No se interpreta.</param>
/// <param name="Practices">Prácticas en el orden del protocolo, que es el orden de la hoja (doc 07 §3.3).</param>
public sealed record ProtocolOrder(
    string ProtocolNumber,
    DateOnly Date,
    string TimeText,
    OrderPatient Patient,
    IReadOnlyList<string> FreeTextLines,
    IReadOnlyList<OrderedPractice> Practices);

/// <summary>Datos del paciente que se guardan (decisión de MATI, 03/12). Todos como texto, tal como figuran.</summary>
/// <param name="HealthInsurance">Obra social. Puede venir truncada (doc 05 §2.2).</param>
public sealed record OrderPatient(string Name, string AgeText, string Physician, string HealthInsurance);

/// <summary>Una práctica pedida.</summary>
/// <param name="Code">Código del LIS como texto exacto: 05 y 001 tienen ceros a la izquierda.</param>
/// <param name="PrintedItems">
/// Subítems impresos debajo de un panel (GOT, BIL T), en orden de lectura. Solo sirven para controlar contra el
/// catálogo: los paneles se expanden por catálogo, no por lo impreso (doc 05 §5).
/// </param>
public sealed record OrderedPractice(string Code, string Name, IReadOnlyList<string> PrintedItems);
