using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Infraestructura.Ia;
using MesaAyuda.Infraestructura.Persistencia;
using MesaAyuda.Infraestructura.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace MesaAyuda.Infraestructura;

public static class InyeccionDeDependencias
{
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection servicios, IConfiguration configuracion)
    {
        // ---------- Persistencia ----------
        var cadena = configuracion.GetConnectionString("MesaAyuda") ?? "Data Source=mesaayuda.db";
        servicios.AddDbContext<MesaAyudaDbContext>(o => o.UseSqlite(cadena));
        servicios.AddScoped<IUnidadDeTrabajo>(sp => sp.GetRequiredService<MesaAyudaDbContext>());
        servicios.AddScoped<ICasoRepositorio, CasoRepositorio>();
        servicios.AddScoped<IUsuarioRepositorio, UsuarioRepositorio>();
        servicios.AddScoped<InicializadorBaseDeDatos>();

        // ---------- Seguridad ----------
        servicios.Configure<OpcionesJwt>(configuracion.GetSection(OpcionesJwt.Seccion));
        servicios.AddSingleton<IGeneradorToken, GeneradorJwt>();
        servicios.AddSingleton<IHasherPassword, HasherPassword>();

        // ---------- Servicio RAG con resiliencia ----------
        var rag = configuracion.GetSection(OpcionesRag.Seccion).Get<OpcionesRag>() ?? new OpcionesRag();
        servicios.AddTransient<PropagadorDeCorrelacion>();

        servicios.AddHttpClient<IAsistenteIa, ClienteRag>(cliente => Configurar(cliente, rag, Timeout.InfiniteTimeSpan))
            .AddHttpMessageHandler<PropagadorDeCorrelacion>()
            .AddResilienceHandler("rag", pipeline =>
            {
                // De afuera hacia adentro: tiempo total → reintentos → circuit breaker → tiempo por intento.
                pipeline.AddTimeout(TimeSpan.FromSeconds(rag.TimeoutTotalSegundos));
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = rag.Reintentos,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromMilliseconds(500),
                });
                pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                {
                    // Si la mitad de las llamadas falla, se deja de insistir 20 s: respuesta rápida y controlada.
                    FailureRatio = 0.5,
                    MinimumThroughput = 4,
                    SamplingDuration = TimeSpan.FromSeconds(Math.Max(60, rag.TimeoutPorIntentoSegundos * 2)),
                    BreakDuration = TimeSpan.FromSeconds(20),
                });
                pipeline.AddTimeout(TimeSpan.FromSeconds(rag.TimeoutPorIntentoSegundos));
            });

        servicios.AddHttpClient(ChequeoSaludRag.NombreCliente, cliente => Configurar(cliente, rag, TimeSpan.FromSeconds(3)));

        servicios.AddHealthChecks()
            .AddDbContextCheck<MesaAyudaDbContext>("base-de-datos", tags: ["listo"])
            .AddCheck<ChequeoSaludRag>("servicio-rag", tags: ["listo"]);

        return servicios;
    }

    private static void Configurar(HttpClient cliente, OpcionesRag rag, TimeSpan timeout)
    {
        cliente.BaseAddress = new Uri(rag.UrlBase);
        cliente.Timeout = timeout; // el timeout real del cliente RAG lo gobierna el pipeline de resiliencia
        if (!string.IsNullOrEmpty(rag.ApiKey))
            cliente.DefaultRequestHeaders.Add("X-Api-Key", rag.ApiKey);
    }
}
