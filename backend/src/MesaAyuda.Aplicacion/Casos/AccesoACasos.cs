using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Casos;

namespace MesaAyuda.Aplicacion.Casos;

/// <summary>Política de visibilidad compartida por todos los casos de uso.</summary>
internal static class AccesoACasos
{
    /// <summary>
    /// Carga el caso aplicando la regla "el Cliente solo ve sus casos". Si no es suyo se responde
    /// 404 (no 403) para no revelar que el caso existe.
    /// </summary>
    public static async Task<Caso> ObtenerVisible(
        this ICasoRepositorio casos, Guid id, IUsuarioActual usuario, CancellationToken ct)
    {
        var caso = await casos.ObtenerConRespuestas(id, ct);
        if (caso is null || (!usuario.EsAnalista && caso.ClienteId != usuario.Id))
            throw new NoEncontradoException("El caso", id);
        return caso;
    }

    public static void ExigirAnalista(this IUsuarioActual usuario, string accion)
    {
        if (!usuario.EsAnalista)
            throw new AccesoDenegadoException($"Solo un analista puede {accion}.");
    }

    public static async Task<string> NombreDe(this IUsuarioRepositorio usuarios, Guid id, CancellationToken ct) =>
        (await usuarios.ObtenerNombres([id], ct)).GetValueOrDefault(id, "Desconocido");
}
