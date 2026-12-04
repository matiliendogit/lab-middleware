using System.Net;
using LabMiddleware.Host.Receiving;
using LabMiddleware.Host.Retention;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// El Host real, con su API, contra la base de prueba de los escenarios. Sin los servicios de fondo: los datos los
/// carga <see cref="PipelineTestHost"/> paso por paso, así cada prueba decide el orden.
/// </summary>
internal sealed class ApiTestHost : WebApplicationFactory<Program>
{
    /// <summary>La IP con la que llegan los pedidos, como si fueran de un puesto de la LAN.</summary>
    public static readonly IPAddress StationAddress = IPAddress.Parse("192.168.1.50");

    private static readonly Type[] BackgroundServices =
    [
        typeof(Bs200eReceiverService),
        typeof(Bs200eIngestionService),
        typeof(PdfFolderService),
        typeof(CrossService),
        typeof(RetentionService),
    ];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Otro ambiente que Development: así no se leen los user secrets de la base de desarrollo.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:LabMiddleware", DatabaseSetUp.Connections.App);
        builder.UseSetting("ConnectionStrings:LabMiddlewarePurge", DatabaseSetUp.Connections.Purge);

        builder.ConfigureTestServices(services =>
        {
            List<ServiceDescriptor> background = services
                .Where(d => d.ServiceType == typeof(IHostedService) && BackgroundServices.Contains(d.ImplementationType))
                .ToList();
            foreach (ServiceDescriptor descriptor in background)
            {
                services.Remove(descriptor);
            }

            services.AddSingleton<IStartupFilter, StationAddressFilter>();
        });
    }

    /// <summary>El servidor de prueba no tiene IP remota: se le pone la de un puesto.</summary>
    private sealed class StationAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.Use((HttpContext context, RequestDelegate nextMiddleware) =>
                {
                    context.Connection.RemoteIpAddress = StationAddress;
                    return nextMiddleware(context);
                });
                next(app);
            };
        }
    }
}
