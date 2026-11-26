using FluentValidation;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Comun;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MesaAyuda.Api.Infraestructura;

/// <summary>Único punto donde las excepciones se convierten en respuestas RFC 9457 (ProblemDetails).</summary>
internal sealed class ManejadorGlobalDeExcepciones(
    IProblemDetailsService problemas, ILogger<ManejadorGlobalDeExcepciones> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excepcion, CancellationToken ct)
    {
        var (estado, titulo) = excepcion switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "La solicitud no es válida"),
            CredencialesInvalidasException => (StatusCodes.Status401Unauthorized, "Credenciales inválidas"),
            AccesoDenegadoException => (StatusCodes.Status403Forbidden, "Acción no permitida"),
            NoEncontradoException => (StatusCodes.Status404NotFound, "Recurso no encontrado"),
            ReglaDeNegocioException => (StatusCodes.Status409Conflict, "Regla de negocio incumplida"),
            ServicioIaNoDisponibleException => (StatusCodes.Status503ServiceUnavailable, "Asistente de IA no disponible"),
            _ => (StatusCodes.Status500InternalServerError, "Error inesperado"),
        };

        if (estado == StatusCodes.Status500InternalServerError)
            logger.LogError(excepcion, "Error no controlado en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
        else
            logger.LogWarning("Solicitud rechazada con {Estado} en {Metodo} {Ruta}: {Motivo}",
                estado, contexto.Request.Method, contexto.Request.Path, excepcion.Message);

        ProblemDetails detalle = excepcion is ValidationException validacion
            ? new ValidationProblemDetails(validacion.Errors
                .GroupBy(e => char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..])
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
            : new ProblemDetails();

        detalle.Status = estado;
        detalle.Title = titulo;
        // Nunca se filtran detalles internos en un 500.
        detalle.Detail = estado == StatusCodes.Status500InternalServerError
            ? "Ocurrió un error inesperado. Si persiste, contacta a soporte con el identificador de traza."
            : excepcion is ValidationException ? "Revisa los campos indicados." : excepcion.Message;
        if (excepcion is ReglaDeNegocioException regla)
            detalle.Extensions["codigo"] = regla.Codigo;
        if (excepcion is ServicioIaNoDisponibleException)
            contexto.Response.Headers.RetryAfter = "30";

        contexto.Response.StatusCode = estado;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            ProblemDetails = detalle,
            Exception = excepcion,
        });
    }
}
