using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Application.Orders;
using LabMiddleware.Host.Receiving;
using LabMiddleware.Instruments.Bs200e.Ingestion;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;

const string ConnectionStringName = "LabMiddleware";

var builder = WebApplication.CreateBuilder(args);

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

var app = builder.Build();

app.Run();
