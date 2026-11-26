using System.Text.Json;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Casos;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Casos;
using MesaAyuda.Dominio.Usuarios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace MesaAyuda.Api.Controllers;

public sealed record CasoPeticion(string Titulo, string Descripcion, Prioridad Prioridad);
public sealed record CambioEstadoPeticion(EstadoCaso Estado);
public sealed record RespuestaPeticion(string Texto);
public sealed record AprobacionPeticion(string? Texto);

/// <summary>Casos de soporte. Un Cliente solo ve y modifica los suyos; un Analista ve todos.</summary>
[ApiController]
[Route("api/casos")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class CasosController(IDespachador despachador) : ControllerBase
{
    /// <summary>Lista casos paginados, con filtro opcional por estado.</summary>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="tamano">Elementos por página (1 a 50).</param>
    /// <param name="estado">Abierto, EnProceso, Resuelto o Cerrado.</param>
    [HttpGet]
    [ProducesResponseType<Paginado<CasoResumenDto>>(StatusCodes.Status200OK)]
    public async Task<Paginado<CasoResumenDto>> Listar(
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 10, [FromQuery] EstadoCaso? estado = null,
        CancellationToken ct = default) =>
        await despachador.Enviar(new ListarCasosConsulta(pagina, tamano, estado), ct);

    /// <summary>Detalle de un caso con su historial de respuestas.</summary>
    /// <remarks>El Cliente solo recibe respuestas publicadas; el Analista ve también las sugerencias de IA pendientes.</remarks>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CasoDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<CasoDetalleDto> Obtener(Guid id, CancellationToken ct) =>
        await despachador.Enviar(new ObtenerCasoConsulta(id), ct);

    /// <summary>Registra un caso a nombre del usuario autenticado. Nace en estado Abierto.</summary>
    [HttpPost]
    [ProducesResponseType<CasoDetalleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CasoDetalleDto>> Crear(CasoPeticion peticion, CancellationToken ct)
    {
        var caso = await despachador.Enviar(new CrearCasoComando(peticion.Titulo, peticion.Descripcion, peticion.Prioridad), ct);
        return CreatedAtAction(nameof(Obtener), new { id = caso.Id }, caso);
    }

    /// <summary>Edita título, descripción y prioridad (no permitido en casos cerrados).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<CasoDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<CasoDetalleDto> Actualizar(Guid id, CasoPeticion peticion, CancellationToken ct) =>
        await despachador.Enviar(new ActualizarCasoComando(id, peticion.Titulo, peticion.Descripcion, peticion.Prioridad), ct);

    /// <summary>Elimina un caso abierto y sin respuestas.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        await despachador.Enviar(new EliminarCasoComando(id), ct);
        return NoContent();
    }

    /// <summary>Avanza el caso un paso: Abierto → EnProceso → Resuelto → Cerrado.</summary>
    /// <remarks>Devuelve 409 si la transición no es la siguiente del flujo o si se intenta cerrar sin respuestas publicadas.</remarks>
    [HttpPatch("{id:guid}/estado")]
    [Authorize(Roles = Roles.Analista)]
    [ProducesResponseType<CasoDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<CasoDetalleDto> CambiarEstado(Guid id, CambioEstadoPeticion peticion, CancellationToken ct) =>
        await despachador.Enviar(new CambiarEstadoComando(id, peticion.Estado), ct);

    /// <summary>Agrega una respuesta escrita por una persona (queda publicada de inmediato).</summary>
    [HttpPost("{id:guid}/respuestas")]
    [ProducesResponseType<RespuestaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RespuestaDto>> Responder(Guid id, RespuestaPeticion peticion, CancellationToken ct)
    {
        var respuesta = await despachador.Enviar(new AgregarRespuestaComando(id, peticion.Texto), ct);
        return CreatedAtAction(nameof(Obtener), new { id }, respuesta);
    }

    /// <summary>Pide al asistente RAG una respuesta sugerida y la guarda con sus fuentes como borrador.</summary>
    /// <remarks>
    /// La sugerencia queda en estado <c>Sugerida</c>: el cliente no la ve hasta que un analista la aprueba.
    /// Si el servicio de IA no responde tras los reintentos se devuelve 503 con <c>Retry-After</c>.
    /// </remarks>
    [HttpPost("{id:guid}/sugerencia")]
    [Authorize(Roles = Roles.Analista)]
    [EnableRateLimiting(Program.PoliticaIa)]
    [ProducesResponseType<RespuestaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RespuestaDto>> Sugerir(Guid id, CancellationToken ct)
    {
        var respuesta = await despachador.Enviar(new SolicitarSugerenciaComando(id), ct);
        return CreatedAtAction(nameof(Obtener), new { id }, respuesta);
    }

    /// <summary>Igual que <c>/sugerencia</c>, pero en Server-Sent Events para mostrar el texto mientras se genera.</summary>
    /// <remarks>Eventos: <c>fuentes</c>, <c>token</c> (varios), <c>guardada</c> (respuesta persistida) o <c>error</c>.</remarks>
    [HttpPost("{id:guid}/sugerencia/stream")]
    [Authorize(Roles = Roles.Analista)]
    [EnableRateLimiting(Program.PoliticaIa)]
    [Produces("text/event-stream")]
    public async Task SugerirEnStreaming(
        Guid id, [FromServices] SugerenciaEnStreaming casoDeUso, [FromServices] IOptions<JsonOptions> json, CancellationToken ct)
    {
        var opciones = json.Value.JsonSerializerOptions;
        try
        {
            await foreach (var evento in casoDeUso.Ejecutar(id, ct))
            {
                if (!Response.HasStarted)
                {
                    Response.ContentType = "text/event-stream";
                    Response.Headers.CacheControl = "no-cache";
                    Response.Headers["X-Accel-Buffering"] = "no";
                }
                var (nombre, datos) = evento switch
                {
                    EventoSugerencia.Fuentes f => ("fuentes", JsonSerializer.Serialize(f.Lista, opciones)),
                    EventoSugerencia.Token t => ("token", JsonSerializer.Serialize(new { texto = t.Texto }, opciones)),
                    EventoSugerencia.Guardada g => ("guardada", JsonSerializer.Serialize(g.Respuesta, opciones)),
                    _ => throw new InvalidOperationException("Evento desconocido"),
                };
                await Response.WriteAsync($"event: {nombre}\ndata: {datos}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (ServicioIaNoDisponibleException ex) when (Response.HasStarted)
        {
            // Con la respuesta ya iniciada no se puede cambiar el código HTTP: el error viaja como evento.
            var datos = JsonSerializer.Serialize(new { detalle = ex.Message }, opciones);
            await Response.WriteAsync($"event: error\ndata: {datos}\n\n", ct);
        }
    }

    /// <summary>Aprueba una sugerencia de IA (opcionalmente con el texto editado) y la publica al cliente.</summary>
    [HttpPost("{id:guid}/respuestas/{respuestaId:guid}/aprobar")]
    [Authorize(Roles = Roles.Analista)]
    [ProducesResponseType<RespuestaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<RespuestaDto> Aprobar(Guid id, Guid respuestaId, AprobacionPeticion? peticion, CancellationToken ct) =>
        await despachador.Enviar(new AprobarSugerenciaComando(id, respuestaId, peticion?.Texto), ct);

    /// <summary>Descarta una sugerencia de IA: queda en el historial interno pero nunca llega al cliente.</summary>
    [HttpPost("{id:guid}/respuestas/{respuestaId:guid}/descartar")]
    [Authorize(Roles = Roles.Analista)]
    [ProducesResponseType<RespuestaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<RespuestaDto> Descartar(Guid id, Guid respuestaId, CancellationToken ct) =>
        await despachador.Enviar(new DescartarSugerenciaComando(id, respuestaId), ct);
}
