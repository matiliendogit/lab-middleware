using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Application.Editing;

/// <summary>Un protocolo que el operador crea a mano: número, fecha, paciente y prácticas pedidas.</summary>
public sealed record ManualProtocolRequest(string Number, DateOnly Date, OrderPatient Patient, IReadOnlyList<RequestedPractice> Practices);

/// <summary>
/// El operador crea un protocolo a mano si el PDF no existe, o corrige los datos de uno (doc 06 §4 y §7; doc 05
/// §6). Lo que cambia queda en auditoría; el original queda en el PDF o en el evento de creación.
/// </summary>
public sealed class ProtocolActions(ICrossStore crossStore, IEditStore editStore)
{
    private const string ProtocolEntity = "Protocol";

    /// <summary>
    /// Crea el protocolo con sus determinaciones, igual que desde un PDF. Los resultados que lo esperaban se cruzan
    /// en la vuelta siguiente del cruce.
    /// </summary>
    public async Task<EditOutcome> CreateManualAsync(ManualProtocolRequest request, OperatorContext who, CancellationToken cancellationToken)
    {
        string number = request.Number.Trim();
        if (!IsValidNumber(number))
        {
            return EditOutcome.Rejected("El número de protocolo tiene que tener solo dígitos.");
        }

        if (request.Practices.Count == 0)
        {
            return EditOutcome.Rejected("El protocolo tiene que pedir al menos una práctica.");
        }

        // D27: el número es único.
        if (await editStore.ProtocolNumberExistsAsync(number, cancellationToken))
        {
            return EditOutcome.Rejected($"Ya existe el protocolo {number}.");
        }

        Catalogs catalogs = await crossStore.LoadCatalogsAsync(cancellationToken);
        List<ExpandedDetermination> determinations = ProtocolExpander.Expand(request.Practices, catalogs.Practices, catalogs.Tests);

        var cases = new List<NewReviewCase>();
        List<string> unknownCodes = ProtocolExpander.UnknownPracticeCodes(determinations);
        if (unknownCodes.Count > 0)
        {
            string reason = "Prácticas que no están en el catálogo: " + string.Join(", ", unknownCodes) + ".";
            cases.Add(new NewReviewCase(ReviewCaseType.UnknownPractice, reason));
        }

        var changes = new EditChanges { NewProtocol = new NewManualProtocol(number, request.Date, request.Patient, determinations, cases) };
        return await SaveAsync(changes, who, cancellationToken);
    }

    /// <summary>
    /// Cambia el número vigente o los datos del paciente. Escenario 10 (decisión de MATI, 03/12): con un número
    /// nuevo, las asignaciones automáticas cuyo PID-5 no lo trae se deshacen y esos resultados vuelven al cruce; los
    /// resultados que traen el número nuevo se cruzan en la vuelta siguiente. Las asignaciones manuales no se tocan.
    /// Cambiar el paciente no vuelve a cruzar nada.
    /// </summary>
    /// <param name="expectedVersion">La versión del protocolo que vio el operador.</param>
    /// <param name="newNumber">Null si no cambia.</param>
    /// <param name="newPatient">Null si no cambia.</param>
    public async Task<EditOutcome> EditAsync(
        long protocolId, uint expectedVersion, string? newNumber, OrderPatient? newPatient, OperatorContext who, CancellationToken cancellationToken)
    {
        ProtocolInfo? protocol = await editStore.GetProtocolAsync(protocolId, cancellationToken);
        if (protocol is null)
        {
            return EditOutcome.Rejected("El protocolo no existe.");
        }

        if (protocol.Version != expectedVersion)
        {
            return EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
        }

        string? number = newNumber?.Trim();
        if (number == protocol.Number)
        {
            number = null;
        }

        if (number is null && newPatient is null)
        {
            return EditOutcome.Rejected("No hay nada para cambiar.");
        }

        if (number is not null)
        {
            if (!IsValidNumber(number))
            {
                return EditOutcome.Rejected("El número de protocolo tiene que tener solo dígitos.");
            }

            if (await editStore.ProtocolNumberExistsAsync(number, cancellationToken))
            {
                return EditOutcome.Rejected($"Ya existe el protocolo {number}.");
            }
        }

        var changes = new EditChanges { ProtocolEdit = new ProtocolEdit(protocolId, expectedVersion, number, newPatient) };
        List<long> undoneResultIds = number is null ? [] : UndoAutomaticAssignmentsWithoutNumber(changes, protocol, number);
        changes.AuditEntries.Add(new AuditEntry(
            "EditProtocol",
            ProtocolEntity,
            protocolId,
            new { protocol.Number, protocol.Patient },
            new { Number = number, Patient = newPatient, UndoneResultIds = undoneResultIds }));

        return await SaveAsync(changes, who, cancellationToken);
    }

    /// <summary>Las asignaciones automáticas que ya no coinciden con el número nuevo (D30: solo exacta y única).</summary>
    private static List<long> UndoAutomaticAssignmentsWithoutNumber(EditChanges changes, ProtocolInfo protocol, string newNumber)
    {
        var undoneResultIds = new List<long>();
        foreach (ProtocolAssignment assignment in protocol.Assignments)
        {
            bool stillMatches = assignment.ProtocolCandidates.Contains(newNumber);
            if (assignment.IsAutomatic && !stillMatches)
            {
                changes.AssignmentsToEnd.Add(assignment.AssignmentId);
                changes.DeterminationsToRefresh.Add(assignment.DeterminationId);
                undoneResultIds.Add(assignment.ResultId);
            }
        }

        return undoneResultIds;
    }

    /// <summary>Regla 8: el número es texto exacto, solo dígitos (como lo lee el PID-5).</summary>
    private static bool IsValidNumber(string number)
    {
        return number.Length > 0 && number.All(char.IsAsciiDigit);
    }

    private async Task<EditOutcome> SaveAsync(EditChanges changes, OperatorContext who, CancellationToken cancellationToken)
    {
        bool saved = await editStore.SaveAsync(changes, who, cancellationToken);
        return saved ? EditOutcome.Applied([]) : EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
    }
}
