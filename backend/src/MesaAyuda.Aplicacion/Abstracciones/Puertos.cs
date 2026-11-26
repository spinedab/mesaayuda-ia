using MesaAyuda.Dominio.Casos;
using MesaAyuda.Dominio.Usuarios;

namespace MesaAyuda.Aplicacion.Abstracciones;

// Puertos de salida: la aplicación los define y la infraestructura los implementa.

public interface ICasoRepositorio
{
    Task<Caso?> ObtenerConRespuestas(Guid id, CancellationToken ct);
    Task<(IReadOnlyList<Caso> Elementos, int Total)> Listar(
        Guid? clienteId, EstadoCaso? estado, int pagina, int tamano, CancellationToken ct);
    void Agregar(Caso caso);
    void Eliminar(Caso caso);
}

public interface IUsuarioRepositorio
{
    Task<Usuario?> ObtenerPorEmail(string email, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, string>> ObtenerNombres(IEnumerable<Guid> ids, CancellationToken ct);
}

public interface IUnidadDeTrabajo
{
    Task<int> GuardarCambios(CancellationToken ct);
}

/// <summary>Usuario autenticado de la petición en curso (sale del JWT).</summary>
public interface IUsuarioActual
{
    Guid Id { get; }
    string Nombre { get; }
    string Rol { get; }
    bool EsAnalista { get; }
}

public interface IHasherPassword
{
    string Hashear(Usuario usuario, string password);
    bool Verificar(Usuario usuario, string password);
}

public sealed record TokenEmitido(string Token, DateTime Expira);

public interface IGeneradorToken
{
    TokenEmitido Generar(Usuario usuario);
}

// ---------- Asistente de IA (servicio RAG) ----------

public sealed record SugerenciaIa(
    string Texto, IReadOnlyList<FuenteCitada> Fuentes, int TokensUsados, bool Anclada, string? Motivo, string Modelo);

public abstract record EventoAsistente
{
    public sealed record Fuentes(IReadOnlyList<FuenteCitada> Lista) : EventoAsistente;
    public sealed record Token(string Texto) : EventoAsistente;
    public sealed record Fin(SugerenciaIa Sugerencia) : EventoAsistente;
}

/// <summary>
/// Puerto hacia el servicio RAG. Las implementaciones lanzan
/// <see cref="Comun.ServicioIaNoDisponibleException"/> cuando se agotan los reintentos.
/// </summary>
public interface IAsistenteIa
{
    Task<SugerenciaIa> Sugerir(string pregunta, Guid casoId, CancellationToken ct);
    IAsyncEnumerable<EventoAsistente> SugerirEnStreaming(string pregunta, Guid casoId, CancellationToken ct);
}
