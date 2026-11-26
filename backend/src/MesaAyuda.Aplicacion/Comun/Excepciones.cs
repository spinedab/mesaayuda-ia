namespace MesaAyuda.Aplicacion.Comun;

/// <summary>El recurso no existe o el usuario no tiene visibilidad sobre él (HTTP 404).</summary>
public sealed class NoEncontradoException(string recurso, object id)
    : Exception($"{recurso} '{id}' no existe.");

/// <summary>El usuario está autenticado pero no puede realizar la acción (HTTP 403).</summary>
public sealed class AccesoDenegadoException(string mensaje) : Exception(mensaje);

/// <summary>Credenciales incorrectas (HTTP 401).</summary>
public sealed class CredencialesInvalidasException() : Exception("Correo o contraseña incorrectos.");

/// <summary>El servicio RAG no respondió tras los reintentos (HTTP 503 controlado).</summary>
public sealed class ServicioIaNoDisponibleException(string mensaje, Exception? interna = null)
    : Exception(mensaje, interna);
