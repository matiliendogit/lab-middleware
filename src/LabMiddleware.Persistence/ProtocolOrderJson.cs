using System.Text.Json;
using LabMiddleware.Application.Orders;

namespace LabMiddleware.Persistence;

/// <summary>Cómo se guarda un <see cref="ProtocolOrder"/> en la columna <c>pdf_document.order_json</c>.</summary>
public static class ProtocolOrderJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static string Serialize(ProtocolOrder order)
    {
        return JsonSerializer.Serialize(order, Options);
    }

    public static ProtocolOrder Deserialize(string json)
    {
        return JsonSerializer.Deserialize<ProtocolOrder>(json, Options)
            ?? throw new InvalidOperationException("El pedido guardado está vacío.");
    }

    /// <summary>Los datos del paciente de un protocolo (<c>protocol.patient_json</c>). Nunca llevan DNI ni saldo.</summary>
    public static string SerializePatient(OrderPatient patient)
    {
        return JsonSerializer.Serialize(patient, Options);
    }

    public static OrderPatient DeserializePatient(string json)
    {
        return JsonSerializer.Deserialize<OrderPatient>(json, Options)
            ?? throw new InvalidOperationException("El paciente guardado está vacío.");
    }
}
