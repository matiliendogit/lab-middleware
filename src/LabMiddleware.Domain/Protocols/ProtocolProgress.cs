namespace LabMiddleware.Domain.Protocols;

/// <summary>Cómo va un protocolo, para la lista de doc 07 §2.2.</summary>
public enum ProtocolStatus
{
    /// <summary>Faltan resultados de este equipo.</summary>
    Partial,

    /// <summary>Tiene algo en revisión.</summary>
    InReview,

    /// <summary>Llegaron todas las determinaciones que hace este equipo.</summary>
    Complete,
}

/// <summary>Avance: recibidas sobre pedidas, contando solo lo que hace este equipo (doc 07 §2.2).</summary>
public sealed record ProtocolProgress(int Received, int Requested, ProtocolStatus Status)
{
    public static ProtocolProgress Of(IEnumerable<DeterminationState> states)
    {
        int received = 0;
        int requested = 0;
        bool anyInReview = false;

        foreach (DeterminationState state in states)
        {
            bool isForThisDevice = state != DeterminationState.NotDoneByThisDevice && state != DeterminationState.UnknownPractice;
            if (!isForThisDevice)
            {
                continue;
            }

            requested++;
            if (state == DeterminationState.Received)
            {
                received++;
            }

            if (state == DeterminationState.InReview)
            {
                anyInReview = true;
            }
        }

        return new ProtocolProgress(received, requested, StatusOf(received, requested, anyInReview));
    }

    private static ProtocolStatus StatusOf(int received, int requested, bool anyInReview)
    {
        if (anyInReview)
        {
            return ProtocolStatus.InReview;
        }

        return received == requested ? ProtocolStatus.Complete : ProtocolStatus.Partial;
    }
}
