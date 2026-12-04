// Lo que responde una acción, tipado para que el contrato OpenAPI lo describa (K29).
global using ApiActionResult = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Ok<LabMiddleware.Host.Api.ActionResponse>,
    Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult>;

using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Editing;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LabMiddleware.Host.Api;

/// <summary>La respuesta de una acción que se aplicó, con sus avisos.</summary>
public sealed record ActionResponse(IReadOnlyList<string> Warnings);

/// <summary>Lo que comparten todos los endpoints de acciones.</summary>
internal static class ApiResponses
{
    /// <summary>
    /// Sin usuarios (D12): la auditoría guarda desde qué puesto, por su IP (decisión de MATI, 03/12; doc 03 §5).
    /// </summary>
    public static OperatorContext Who(HttpContext context)
    {
        return new OperatorContext(Operator: null, Workstation: context.Connection.RemoteIpAddress?.ToString());
    }

    /// <summary>Aplicada → 200; otro puesto cambió lo mismo → 409; no vale → 400 (doc 02 §6, ProblemDetails).</summary>
    public static ApiActionResult From(EditOutcome outcome)
    {
        if (outcome.Status == EditStatus.Applied)
        {
            return TypedResults.Ok(new ActionResponse(outcome.Warnings));
        }

        return ProblemFor(outcome);
    }

    /// <summary>Una acción que no se aplicó: 409 si otro puesto cambió lo mismo, 400 si no vale.</summary>
    public static ProblemHttpResult ProblemFor(EditOutcome outcome)
    {
        if (outcome.Status == EditStatus.Conflict)
        {
            return Problem(outcome.Message, StatusCodes.Status409Conflict, "Otro puesto cambió este dato");
        }

        return Problem(outcome.Message, StatusCodes.Status400BadRequest, "La acción no se aplicó");
    }

    /// <summary>
    /// Los números que tipea el operador viajan como texto (K28) y los lee el backend, con coma o punto (H9).
    /// Null si no se mandó ninguno.
    /// </summary>
    public static bool TryReadNumber(string? text, out decimal? number)
    {
        number = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!OperatorNumberParser.TryParse(text, out decimal parsed))
        {
            return false;
        }

        number = parsed;
        return true;
    }

    public static ProblemHttpResult NotANumber(string field)
    {
        return Problem(
            $"{field} tiene que ser un número, con coma o punto decimal y sin separador de miles.",
            StatusCodes.Status400BadRequest,
            "La acción no se aplicó");
    }

    public static ProblemHttpResult Problem(string? detail, int statusCode, string title)
    {
        return TypedResults.Problem(detail, statusCode: statusCode, title: title);
    }
}
