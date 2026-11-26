namespace MesaAyuda.Aplicacion.Abstracciones;

// CQRS con un mediador propio y mínimo (ver docs/adr/0001): mismas ideas que MediatR
// (solicitud → manejador + comportamientos transversales) sin depender de una librería
// que pasó a licencia comercial.

public interface ISolicitud<out TRespuesta>;

/// <summary>Cambia estado. Se valida y se registra en el pipeline.</summary>
public interface IComando<out TRespuesta> : ISolicitud<TRespuesta>;

/// <summary>Solo lee. No debe tener efectos secundarios.</summary>
public interface IConsulta<out TRespuesta> : ISolicitud<TRespuesta>;

public interface IManejador<in TSolicitud, TRespuesta> where TSolicitud : ISolicitud<TRespuesta>
{
    Task<TRespuesta> Manejar(TSolicitud solicitud, CancellationToken ct);
}

public delegate Task<TRespuesta> Siguiente<TRespuesta>();

/// <summary>Decorador transversal del pipeline (validación, logging…).</summary>
public interface IComportamiento<TSolicitud, TRespuesta> where TSolicitud : ISolicitud<TRespuesta>
{
    Task<TRespuesta> Manejar(TSolicitud solicitud, Siguiente<TRespuesta> siguiente, CancellationToken ct);
}

public interface IDespachador
{
    Task<TRespuesta> Enviar<TRespuesta>(ISolicitud<TRespuesta> solicitud, CancellationToken ct = default);
}
