using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Casos;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace MesaAyuda.Infraestructura.Ia;

public sealed class OpcionesRag
{
    public const string Seccion = "Rag";

    public string UrlBase { get; set; } = "http://localhost:8000";
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutPorIntentoSegundos { get; set; } = 60;
    public int TimeoutTotalSegundos { get; set; } = 150;
    public int Reintentos { get; set; } = 2;
}

/// <summary>
/// Adaptador (anticorrupción) del servicio RAG en Python: traduce su contrato snake_case al
/// modelo de la aplicación y convierte cualquier fallo de red en una excepción controlada.
/// Timeout, reintentos y circuit breaker se configuran en el pipeline del HttpClient.
/// </summary>
internal sealed class ClienteRag(HttpClient http, ILogger<ClienteRag> logger) : IAsistenteIa
{
    private const string MensajeNoDisponible =
        "El asistente de IA no está disponible en este momento. Intenta de nuevo en unos minutos o responde manualmente.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<SugerenciaIa> Sugerir(string pregunta, Guid casoId, CancellationToken ct)
    {
        try
        {
            using var respuesta = await http.PostAsJsonAsync("/preguntar", new PeticionRag(pregunta, casoId.ToString()), Json, ct);
            respuesta.EnsureSuccessStatusCode();
            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaRag>(Json, ct)
                ?? throw new JsonException("Respuesta vacía del servicio RAG");
            return cuerpo.ASugerencia();
        }
        catch (Exception ex) when (EsFalloDelServicio(ex, ct))
        {
            logger.LogError(ex, "El servicio RAG no respondió para el caso {CasoId}", casoId);
            throw new ServicioIaNoDisponibleException(MensajeNoDisponible, ex);
        }
    }

    public async IAsyncEnumerable<EventoAsistente> SugerirEnStreaming(
        string pregunta, Guid casoId, [EnumeratorCancellation] CancellationToken ct)
    {
        using var respuesta = await Protegido(async () =>
        {
            var peticion = new HttpRequestMessage(HttpMethod.Post, "/preguntar/stream")
            {
                Content = JsonContent.Create(new PeticionRag(pregunta, casoId.ToString()), options: Json),
            };
            var r = await http.SendAsync(peticion, HttpCompletionOption.ResponseHeadersRead, ct);
            r.EnsureSuccessStatusCode();
            return r;
        }, casoId, ct);

        await using var flujo = await respuesta.Content.ReadAsStreamAsync(ct);
        using var lector = new StreamReader(flujo);
        string? evento = null;
        while (await Protegido(async () => await lector.ReadLineAsync(ct), casoId, ct) is { } linea)
        {
            if (linea.StartsWith("event:", StringComparison.Ordinal))
            {
                evento = linea[6..].Trim();
                continue;
            }
            if (!linea.StartsWith("data:", StringComparison.Ordinal) || evento is null)
                continue;

            var datos = linea[5..].Trim();
            switch (evento)
            {
                case "fuentes":
                    yield return new EventoAsistente.Fuentes(
                        [.. JsonSerializer.Deserialize<List<FuenteRag>>(datos, Json)!.Select(f => f.AFuente())]);
                    break;
                case "token":
                    yield return new EventoAsistente.Token(JsonSerializer.Deserialize<TokenRag>(datos, Json)!.Texto);
                    break;
                case "fin":
                    yield return new EventoAsistente.Fin(JsonSerializer.Deserialize<RespuestaRag>(datos, Json)!.ASugerencia());
                    yield break;
                case "error":
                    logger.LogError("El servicio RAG informó un error en streaming para el caso {CasoId}: {Detalle}", casoId, datos);
                    throw new ServicioIaNoDisponibleException(MensajeNoDisponible);
            }
        }
    }

    private async Task<T> Protegido<T>(Func<Task<T>> accion, Guid casoId, CancellationToken ct)
    {
        try
        {
            return await accion();
        }
        catch (Exception ex) when (EsFalloDelServicio(ex, ct))
        {
            logger.LogError(ex, "El servicio RAG no respondió (streaming) para el caso {CasoId}", casoId);
            throw new ServicioIaNoDisponibleException(MensajeNoDisponible, ex);
        }
    }

    /// <summary>Fallos atribuibles al servicio remoto; una cancelación del propio cliente no lo es.</summary>
    private static bool EsFalloDelServicio(Exception ex, CancellationToken ct) => ex switch
    {
        HttpRequestException or TimeoutRejectedException or BrokenCircuitException or JsonException or IOException => true,
        OperationCanceledException => !ct.IsCancellationRequested,
        _ => false,
    };

    // ---------- contrato del servicio Python ----------
    private sealed record PeticionRag(string Pregunta, string CasoId);

    private sealed record TokenRag(string Texto);

    private sealed record FuenteRag(string Documento, string Seccion, int? Pagina, string Fragmento, double Puntaje, bool Citada)
    {
        public FuenteCitada AFuente() => new(Documento, Seccion, Pagina, Fragmento, Puntaje, Citada);
    }

    private sealed record RespuestaRag(
        string Respuesta, List<FuenteRag> Fuentes, int TokensUsados, bool Anclada, string? Motivo, string? Modelo)
    {
        public SugerenciaIa ASugerencia() =>
            new(Respuesta, [.. Fuentes.Select(f => f.AFuente())], TokensUsados, Anclada, Motivo, Modelo ?? "desconocido");
    }
}
