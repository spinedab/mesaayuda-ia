using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Casos;
using MesaAyuda.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace MesaAyuda.Infraestructura.Persistencia;

internal sealed class CasoRepositorio(MesaAyudaDbContext db) : ICasoRepositorio
{
    public Task<Caso?> ObtenerConRespuestas(Guid id, CancellationToken ct) =>
        db.Casos.Include(c => c.Respuestas).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<(IReadOnlyList<Caso> Elementos, int Total)> Listar(
        Guid? clienteId, EstadoCaso? estado, int pagina, int tamano, CancellationToken ct)
    {
        var consulta = db.Casos.AsNoTracking();
        if (clienteId is { } cliente)
            consulta = consulta.Where(c => c.ClienteId == cliente);
        if (estado is { } filtro)
            consulta = consulta.Where(c => c.Estado == filtro);

        var total = await consulta.CountAsync(ct);
        var elementos = await consulta
            .OrderByDescending(c => c.FechaCreacion)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Include(c => c.Respuestas)
            .AsSplitQuery()
            .ToListAsync(ct);
        return (elementos, total);
    }

    public void Agregar(Caso caso) => db.Casos.Add(caso);

    public void Eliminar(Caso caso) => db.Casos.Remove(caso);
}

internal sealed class UsuarioRepositorio(MesaAyudaDbContext db) : IUsuarioRepositorio
{
    public Task<Usuario?> ObtenerPorEmail(string email, CancellationToken ct) =>
        db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, ct);

    public async Task<IReadOnlyDictionary<Guid, string>> ObtenerNombres(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var lista = ids.ToList();
        return await db.Usuarios.AsNoTracking()
            .Where(u => lista.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre, ct);
    }
}
