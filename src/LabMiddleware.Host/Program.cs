using LabMiddleware.Host.Receiving;
using LabMiddleware.Instruments.Bs200e.Receiving;

var builder = WebApplication.CreateBuilder(args);

// Receptor del BS-200E: guarda cada mensaje en el diario y responde el ACK (H4a).
// La configuración sale de appsettings (D29); si es inválida, el receptor no arranca y dice por qué.
Bs200eReceiverOptions receiverOptions =
    builder.Configuration.GetSection(Bs200eReceiverOptions.SectionName).Get<Bs200eReceiverOptions>()
    ?? throw new InvalidOperationException($"Falta la sección {Bs200eReceiverOptions.SectionName} en appsettings.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(receiverOptions);
builder.Services.AddSingleton<Bs200eTcpReceiver>();
builder.Services.AddHostedService<Bs200eReceiverService>();

var app = builder.Build();

app.Run();
