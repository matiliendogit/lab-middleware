using System.Reflection;
using System.Text.Json.Serialization;
using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Editing;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Application.Orders;
using LabMiddleware.Host.Api;
using LabMiddleware.Host.Receiving;
using LabMiddleware.Host.Retention;
using LabMiddleware.Instruments.Bs200e.Ingestion;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;

const string ConnectionStringName = "LabMiddleware";
const string PurgeConnectionStringName = "LabMiddlewarePurge";

// El nombre con el que Install-LabMiddleware.ps1 registra el servicio (H13).
const string ServiceName = "LabMiddleware";

// H13: la raíz del contenido es siempre la carpeta del programa, no el directorio actual (que, como servicio de
// Windows, es System32): así encuentra appsettings y wwwroot desde donde sea que se lo arranque.
var builderOptions = new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
};
var builder = WebApplication.CreateBuilder(builderOptions);
builder.Services.AddWindowsService(options => options.ServiceName = ServiceName);

// Receptor del BS-200E: guarda cada mensaje en el diario y responde el ACK (H4a).
// La configuración sale de appsettings (D29); si es inválida, el receptor no arranca y dice por qué.
Bs200eReceiverOptions receiverOptions =
    builder.Configuration.GetSection(Bs200eReceiverOptions.SectionName).Get<Bs200eReceiverOptions>()
    ?? throw new InvalidOperationException($"Falta la sección {Bs200eReceiverOptions.SectionName} en appsettings.");

// Base de datos, con el rol de aplicación (lab_app). En desarrollo, la cadena va en user secrets (CLAUDE.md, Entorno).
string connectionString =
    builder.Configuration.GetConnectionString(ConnectionStringName)
    ?? throw new InvalidOperationException(
        $"Falta ConnectionStrings:{ConnectionStringName}. En desarrollo va en user secrets; en LABO-05, en appsettings.Production.json.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(receiverOptions);
builder.Services.AddSingleton<Bs200eTcpReceiver>();
builder.Services.AddHostedService<Bs200eReceiverService>();

// Ingesta (H5b): lleva lo del diario a la base. Va aparte del receptor, que nunca espera a la base (R11).
builder.Services.AddDbContextFactory<LabDbContext>(options => LabDbContextOptions.Configure(options, connectionString));
builder.Services.AddSingleton<IReceivedMessageStore, ReceivedMessageStore>();
builder.Services.AddSingleton<Bs200eJournalIngestion>();
builder.Services.AddHostedService<Bs200eIngestionService>();

// Protocolos (H7b): lee los PDF de la carpeta compartida, guarda una copia local y los guarda en la base.
PdfFolderOptions pdfFolderOptions =
    builder.Configuration.GetSection(PdfFolderOptions.SectionName).Get<PdfFolderOptions>()
    ?? throw new InvalidOperationException($"Falta la sección {PdfFolderOptions.SectionName} en appsettings.");

builder.Services.AddSingleton(pdfFolderOptions);
builder.Services.AddSingleton<IReceivedPdfStore, ReceivedPdfStore>();
builder.Services.AddSingleton<PdfFolderPoller>();
builder.Services.AddHostedService<PdfFolderService>();

// Cruce (H8): de los PDF a protocolos virtuales y de los resultados a sus determinaciones.
CrossOptions crossOptions = builder.Configuration.GetSection(CrossOptions.SectionName).Get<CrossOptions>() ?? new CrossOptions();
builder.Services.AddSingleton(crossOptions);
builder.Services.AddSingleton<ICrossStore, CrossStore>();
builder.Services.AddSingleton<CrossWorker>();
builder.Services.AddHostedService<CrossService>();

// Acciones del operador (H9) y configuración del mapeo (H10a).
builder.Services.AddSingleton<IEditStore, EditStore>();
builder.Services.AddSingleton<ResultValueEditor>();
builder.Services.AddSingleton<ReviewActions>();
builder.Services.AddSingleton<AssignmentActions>();
builder.Services.AddSingleton<ProtocolActions>();
builder.Services.AddSingleton<MappingStore>();

// Retención (H12, D20): la purga corre con su propio rol (lab_purge), el único que puede borrar lo recibido.
string purgeConnectionString =
    builder.Configuration.GetConnectionString(PurgeConnectionStringName)
    ?? throw new InvalidOperationException(
        $"Falta ConnectionStrings:{PurgeConnectionStringName} (rol lab_purge). En desarrollo va en user secrets; en LABO-05, en appsettings.Production.json.");
RetentionOptions retentionOptions =
    builder.Configuration.GetSection(RetentionOptions.SectionName).Get<RetentionOptions>() ?? new RetentionOptions();

builder.Services.AddSingleton(retentionOptions);
builder.Services.AddSingleton(new RetentionPurge(purgeConnectionString));
builder.Services.AddSingleton<RetentionStatus>();
builder.Services.AddHostedService<RetentionService>();

// API (H10a): errores como ProblemDetails, enums por nombre y contrato OpenAPI en /openapi/v1.json.
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());

    // Los números van como números: así el contrato no dice "número o texto" y el front los tipa bien (K29).
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddOpenApi(options => options.AddSchemaTransformer(OpenApiEnums.ListNamesAsync));

var app = builder.Build();

// El front compilado (npm run build) vive en wwwroot (D31). Las rutas del front caen en index.html.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapOpenApi();
app.MapLabApi();
app.MapFallbackToFile("index.html");

// Así se sabe qué versión corre en LABO-05 (Visor de eventos).
string version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
app.Logger.LogInformation("LabMiddleware {Version} iniciado en {Environment}.", version, app.Environment.EnvironmentName);

app.Run();

/// <summary>Visible para las pruebas de la API (WebApplicationFactory).</summary>
public partial class Program;

