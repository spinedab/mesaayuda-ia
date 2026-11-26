using System.Diagnostics;
using FluentValidation;
using MesaAyuda.Aplicacion.Abstracciones;
using Microsoft.Extensions.Logging;

namespace MesaAyuda.Aplicacion.Comun;

/// <summary>Ejecuta los validadores de FluentValidation antes de llegar al manejador.</summary>
internal sealed class ComportamientoValidacion<TSolicitud, TRespuesta>(IEnumerable<IValidator<TSolicitud>> validadores)
    : IComportamiento<TSolicitud, TRespuesta> where TSolicitud : ISolicitud<TRespuesta>
{
    public async Task<TRespuesta> Manejar(TSolicitud solicitud, Siguiente<TRespuesta> siguiente, CancellationToken ct)
    {
        var fallos = validadores
            .Select(v => v.Validate(solicitud))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();
        if (fallos.Count > 0)
            throw new ValidationException(fallos);
        return await siguiente();
    }
}

/// <summary>Logging estructurado de cada caso de uso: nombre, usuario, duración y resultado.</summary>
internal sealed partial class ComportamientoLogging<TSolicitud, TRespuesta>(
    ILogger<ComportamientoLogging<TSolicitud, TRespuesta>> logger, IUsuarioActual usuario)
    : IComportamiento<TSolicitud, TRespuesta> where TSolicitud : ISolicitud<TRespuesta>
{
    public async Task<TRespuesta> Manejar(TSolicitud solicitud, Siguiente<TRespuesta> siguiente, CancellationToken ct)
    {
        var nombre = typeof(TSolicitud).Name;
        var reloj = Stopwatch.StartNew();
        try
        {
            var respuesta = await siguiente();
            logger.LogInformation("Caso de uso {CasoDeUso} completado en {DuracionMs} ms por {UsuarioId} ({Rol})",
                nombre, reloj.ElapsedMilliseconds, usuario.Id, usuario.Rol);
            return respuesta;
        }
        catch (Exception ex)
        {
            logger.LogWarning("Caso de uso {CasoDeUso} falló en {DuracionMs} ms por {UsuarioId}: {TipoError}",
                nombre, reloj.ElapsedMilliseconds, usuario.Id, ex.GetType().Name);
            throw;
        }
    }
}
