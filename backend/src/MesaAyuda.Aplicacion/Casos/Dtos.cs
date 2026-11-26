using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Casos;

namespace MesaAyuda.Aplicacion.Casos;

public sealed record RespuestaDto(
    Guid Id, string Texto, TipoAutor TipoAutor, string AutorNombre, EstadoRespuesta Estado,
    IReadOnlyList<FuenteCitada> Fuentes, DateTime Fecha, bool? Anclada, string? MotivoIa,
    int TokensUsados, bool EditadaPorAnalista, DateTime? FechaPublicacion);

public sealed record CasoResumenDto(
    Guid Id, string Titulo, Prioridad Prioridad, EstadoCaso Estado, DateTime FechaCreacion,
    Guid ClienteId, string ClienteNombre, int Respuestas, int SugerenciasPendientes);

public sealed record CasoDetalleDto(
    Guid Id, string Titulo, string Descripcion, Prioridad Prioridad, EstadoCaso Estado, DateTime FechaCreacion,
    Guid ClienteId, string ClienteNombre, IReadOnlyList<RespuestaDto> Respuestas);

internal static class Mapeos
{
    public static RespuestaDto ADto(this Respuesta r) => new(
        r.Id, r.Texto, r.TipoAutor, r.AutorNombre, r.Estado, r.Fuentes, r.Fecha, r.Anclada, r.MotivoIa,
        r.TokensUsados, r.EditadaPorAnalista, r.FechaPublicacion);

    /// <summary>El cliente solo ve respuestas publicadas; los borradores de IA son internos del analista.</summary>
    public static IEnumerable<Respuesta> VisiblesPara(this Caso caso, IUsuarioActual usuario) =>
        caso.Respuestas
            .Where(r => usuario.EsAnalista || r.Estado == EstadoRespuesta.Publicada)
            .OrderBy(r => r.Fecha);

    public static CasoDetalleDto ADetalle(this Caso caso, IUsuarioActual usuario, string clienteNombre) => new(
        caso.Id, caso.Titulo, caso.Descripcion, caso.Prioridad, caso.Estado, caso.FechaCreacion,
        caso.ClienteId, clienteNombre, [.. caso.VisiblesPara(usuario).Select(r => r.ADto())]);

    public static CasoResumenDto AResumen(this Caso caso, IUsuarioActual usuario, string clienteNombre) => new(
        caso.Id, caso.Titulo, caso.Prioridad, caso.Estado, caso.FechaCreacion, caso.ClienteId, clienteNombre,
        caso.Respuestas.Count(r => r.Estado == EstadoRespuesta.Publicada),
        usuario.EsAnalista ? caso.Respuestas.Count(r => r.Estado == EstadoRespuesta.Sugerida) : 0);
}
