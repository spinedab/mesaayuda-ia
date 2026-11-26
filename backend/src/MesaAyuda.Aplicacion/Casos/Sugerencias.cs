using System.Runtime.CompilerServices;
using FluentValidation;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Casos;
using Microsoft.Extensions.Logging;

namespace MesaAyuda.Aplicacion.Casos;

// ---------- Pedir sugerencia a la IA ----------
public sealed record SolicitarSugerenciaComando(Guid CasoId) : IComando<RespuestaDto>;

internal sealed class SolicitarSugerenciaManejador(
    ICasoRepositorio casos, IAsistenteIa asistente, IUnidadDeTrabajo unidad, IUsuarioActual usuario,
    TimeProvider reloj, ILogger<SolicitarSugerenciaManejador> logger)
    : IManejador<SolicitarSugerenciaComando, RespuestaDto>
{
    public async Task<RespuestaDto> Manejar(SolicitarSugerenciaComando comando, CancellationToken ct)
    {
        // Human-in-the-loop: la IA redacta un borrador para el analista, nunca responde al cliente.
        usuario.ExigirAnalista("pedir sugerencias a la IA");
        var caso = await casos.ObtenerVisible(comando.CasoId, usuario, ct);

        var sugerencia = await asistente.Sugerir(caso.PreguntaParaAsistente, caso.Id, ct);
        var respuesta = caso.RegistrarSugerenciaIa(sugerencia.Texto, sugerencia.Fuentes, sugerencia.Anclada,
            sugerencia.Motivo, sugerencia.TokensUsados, sugerencia.Modelo, reloj.GetUtcNow().UtcDateTime);
        await unidad.GuardarCambios(ct);

        logger.LogInformation(
            "Sugerencia de IA guardada para el caso {CasoId}: anclada={Anclada}, fuentes={Fuentes}, tokens={Tokens}",
            caso.Id, sugerencia.Anclada, sugerencia.Fuentes.Count, sugerencia.TokensUsados);
        return respuesta.ADto();
    }
}

// ---------- Variante en streaming (SSE) ----------
public abstract record EventoSugerencia
{
    public sealed record Fuentes(IReadOnlyList<FuenteCitada> Lista) : EventoSugerencia;
    public sealed record Token(string Texto) : EventoSugerencia;
    public sealed record Guardada(RespuestaDto Respuesta) : EventoSugerencia;
}

/// <summary>
/// Mismo caso de uso que <see cref="SolicitarSugerenciaComando"/>, pero emitiendo el texto a medida
/// que el LLM lo genera. No pasa por el despachador porque devuelve un flujo, no un valor.
/// </summary>
public sealed class SugerenciaEnStreaming(
    ICasoRepositorio casos, IAsistenteIa asistente, IUnidadDeTrabajo unidad, IUsuarioActual usuario, TimeProvider reloj)
{
    public async IAsyncEnumerable<EventoSugerencia> Ejecutar(Guid casoId, [EnumeratorCancellation] CancellationToken ct)
    {
        usuario.ExigirAnalista("pedir sugerencias a la IA");
        var caso = await casos.ObtenerVisible(casoId, usuario, ct);

        await foreach (var evento in asistente.SugerirEnStreaming(caso.PreguntaParaAsistente, caso.Id, ct))
        {
            switch (evento)
            {
                case EventoAsistente.Fuentes f:
                    yield return new EventoSugerencia.Fuentes(f.Lista);
                    break;
                case EventoAsistente.Token t:
                    yield return new EventoSugerencia.Token(t.Texto);
                    break;
                case EventoAsistente.Fin fin:
                    var s = fin.Sugerencia;
                    var respuesta = caso.RegistrarSugerenciaIa(s.Texto, s.Fuentes, s.Anclada, s.Motivo,
                        s.TokensUsados, s.Modelo, reloj.GetUtcNow().UtcDateTime);
                    await unidad.GuardarCambios(ct);
                    yield return new EventoSugerencia.Guardada(respuesta.ADto());
                    break;
            }
        }
    }
}

// ---------- Aprobar (y opcionalmente editar) ----------
public sealed record AprobarSugerenciaComando(Guid CasoId, Guid RespuestaId, string? TextoEditado) : IComando<RespuestaDto>;

internal sealed class AprobarSugerenciaValidador : AbstractValidator<AprobarSugerenciaComando>
{
    public AprobarSugerenciaValidador() =>
        RuleFor(c => c.TextoEditado).MaximumLength(4000).WithMessage("La respuesta no puede superar 4000 caracteres.");
}

internal sealed class AprobarSugerenciaManejador(
    ICasoRepositorio casos, IUnidadDeTrabajo unidad, IUsuarioActual usuario, TimeProvider reloj)
    : IManejador<AprobarSugerenciaComando, RespuestaDto>
{
    public async Task<RespuestaDto> Manejar(AprobarSugerenciaComando comando, CancellationToken ct)
    {
        usuario.ExigirAnalista("aprobar respuestas de IA");
        var caso = await casos.ObtenerVisible(comando.CasoId, usuario, ct);
        var respuesta = caso.AprobarSugerencia(comando.RespuestaId, usuario.Id, comando.TextoEditado,
            reloj.GetUtcNow().UtcDateTime);
        await unidad.GuardarCambios(ct);
        return respuesta.ADto();
    }
}

// ---------- Descartar ----------
public sealed record DescartarSugerenciaComando(Guid CasoId, Guid RespuestaId) : IComando<RespuestaDto>;

internal sealed class DescartarSugerenciaManejador(ICasoRepositorio casos, IUnidadDeTrabajo unidad, IUsuarioActual usuario)
    : IManejador<DescartarSugerenciaComando, RespuestaDto>
{
    public async Task<RespuestaDto> Manejar(DescartarSugerenciaComando comando, CancellationToken ct)
    {
        usuario.ExigirAnalista("descartar respuestas de IA");
        var caso = await casos.ObtenerVisible(comando.CasoId, usuario, ct);
        var respuesta = caso.DescartarSugerencia(comando.RespuestaId);
        await unidad.GuardarCambios(ct);
        return respuesta.ADto();
    }
}
