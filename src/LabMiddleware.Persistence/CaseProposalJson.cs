using System.Text.Json;
using LabMiddleware.Domain.Cross;

namespace LabMiddleware.Persistence;

/// <summary>Cómo se guarda la propuesta de un caso en <c>review_case.proposal_json</c>.</summary>
public static class CaseProposalJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string? Write(CaseProposal? proposal)
    {
        return proposal is null ? null : JsonSerializer.Serialize(proposal, Options);
    }

    public static CaseProposal? Read(string? proposalJson)
    {
        return proposalJson is null ? null : JsonSerializer.Deserialize<CaseProposal>(proposalJson, Options);
    }
}