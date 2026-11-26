using System.Collections.Concurrent;
using MesaAyuda.Aplicacion.Abstracciones;
using Microsoft.Extensions.DependencyInjection;

namespace MesaAyuda.Aplicacion.Comun;

/// <summary>Resuelve el manejador de una solicitud y lo envuelve con los comportamientos registrados.</summary>
internal sealed class Despachador(IServiceProvider proveedor) : IDespachador
{
    private static readonly ConcurrentDictionary<Type, object> Envolturas = new();

    public Task<TRespuesta> Enviar<TRespuesta>(ISolicitud<TRespuesta> solicitud, CancellationToken ct = default)
    {
        var envoltura = (EnvolturaBase<TRespuesta>)Envolturas.GetOrAdd(solicitud.GetType(), tipo =>
            Activator.CreateInstance(typeof(Envoltura<,>).MakeGenericType(tipo, typeof(TRespuesta)))!);
        return envoltura.Manejar(solicitud, proveedor, ct);
    }

    private abstract class EnvolturaBase<TRespuesta>
    {
        public abstract Task<TRespuesta> Manejar(ISolicitud<TRespuesta> solicitud, IServiceProvider sp, CancellationToken ct);
    }

    private sealed class Envoltura<TSolicitud, TRespuesta> : EnvolturaBase<TRespuesta>
        where TSolicitud : ISolicitud<TRespuesta>
    {
        public override Task<TRespuesta> Manejar(ISolicitud<TRespuesta> solicitud, IServiceProvider sp, CancellationToken ct)
        {
            var tipada = (TSolicitud)solicitud;
            var manejador = sp.GetRequiredService<IManejador<TSolicitud, TRespuesta>>();
            Siguiente<TRespuesta> canal = () => manejador.Manejar(tipada, ct);
            foreach (var comportamiento in sp.GetServices<IComportamiento<TSolicitud, TRespuesta>>().Reverse())
            {
                var siguiente = canal;
                canal = () => comportamiento.Manejar(tipada, siguiente, ct);
            }
            return canal();
        }
    }
}
