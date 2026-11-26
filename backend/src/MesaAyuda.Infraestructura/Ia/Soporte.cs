using System.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MesaAyuda.Infraestructura.Ia;

/// <summary>Propaga el id de traza de la petición hacia el RAG para correlacionar los logs de ambos servicios.</summary>
internal sealed class PropagadorDeCorrelacion : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken ct)
    {
        if (Activity.Current is { } actividad)
            peticion.Headers.TryAddWithoutValidation("X-Correlation-Id", actividad.TraceId.ToString());
        return base.SendAsync(peticion, ct);
    }
}

/// <summary>Health check del servicio RAG: degradado (no caído) si no responde, porque la API sigue siendo útil.</summary>
internal sealed class ChequeoSaludRag(IHttpClientFactory fabrica) : IHealthCheck
{
    public const string NombreCliente = "rag-salud";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext contexto, CancellationToken ct = default)
    {
        try
        {
            using var respuesta = await fabrica.CreateClient(NombreCliente).GetAsync("/health", ct);
            var cuerpo = await respuesta.Content.ReadAsStringAsync(ct);
            return respuesta.IsSuccessStatusCode && cuerpo.Contains("\"ok\"", StringComparison.Ordinal)
                ? HealthCheckResult.Healthy("Servicio RAG disponible")
                : HealthCheckResult.Degraded($"Servicio RAG respondió {(int)respuesta.StatusCode}: {cuerpo}");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return HealthCheckResult.Degraded("Servicio RAG no disponible", ex);
        }
    }
}
