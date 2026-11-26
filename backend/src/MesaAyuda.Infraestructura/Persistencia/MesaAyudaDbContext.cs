using System.Text.Json;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Casos;
using MesaAyuda.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MesaAyuda.Infraestructura.Persistencia;

/// <summary>El DbContext es además la Unidad de Trabajo: un SaveChanges = una transacción por caso de uso.</summary>
public sealed class MesaAyudaDbContext(DbContextOptions<MesaAyudaDbContext> opciones)
    : DbContext(opciones), IUnidadDeTrabajo
{
    public DbSet<Caso> Casos => Set<Caso>();
    public DbSet<Respuesta> Respuestas => Set<Respuesta>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public Task<int> GuardarCambios(CancellationToken ct) => SaveChangesAsync(ct);

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        // SQLite no guarda el Kind: se fuerza UTC al leer para que el JSON salga con "Z".
        configuracion.Properties<DateTime>().HaveConversion<ConversorUtc>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.Entity<Usuario>(u =>
        {
            u.ToTable("Usuarios");
            u.HasKey(x => x.Id);
            u.Property(x => x.Id).ValueGeneratedNever();
            u.Property(x => x.Nombre).HasMaxLength(120).IsRequired();
            u.Property(x => x.Email).HasMaxLength(200).IsRequired();
            u.Property(x => x.Rol).HasMaxLength(20).IsRequired();
            u.Property(x => x.HashPassword).IsRequired();
            u.HasIndex(x => x.Email).IsUnique();
        });

        modelo.Entity<Caso>(c =>
        {
            c.ToTable("Casos");
            c.HasKey(x => x.Id);
            c.Property(x => x.Id).ValueGeneratedNever();
            c.Property(x => x.Titulo).HasMaxLength(120).IsRequired();
            c.Property(x => x.Descripcion).HasMaxLength(2000).IsRequired();
            c.Property(x => x.Prioridad).HasConversion<string>().HasMaxLength(20);
            c.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            c.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
            c.HasMany(x => x.Respuestas).WithOne().HasForeignKey(r => r.CasoId).OnDelete(DeleteBehavior.Cascade);
            c.Navigation(x => x.Respuestas).UsePropertyAccessMode(PropertyAccessMode.Field);
            c.Ignore(x => x.TieneRespuestaPublicada);
            c.Ignore(x => x.PreguntaParaAsistente);
            // Índices para los dos accesos del listado: por cliente y por estado, ordenados por fecha.
            c.HasIndex(x => new { x.ClienteId, x.FechaCreacion });
            c.HasIndex(x => new { x.Estado, x.FechaCreacion });
        });

        modelo.Entity<Respuesta>(r =>
        {
            r.ToTable("Respuestas");
            r.HasKey(x => x.Id);
            // Clave generada en el dominio: sin esto EF asumiría que la entidad ya existe (UPDATE en vez de INSERT).
            r.Property(x => x.Id).ValueGeneratedNever();
            r.Property(x => x.Texto).HasMaxLength(8000).IsRequired();
            r.Property(x => x.AutorNombre).HasMaxLength(160).IsRequired();
            r.Property(x => x.TipoAutor).HasConversion<string>().HasMaxLength(20);
            r.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            r.Property(x => x.MotivoIa).HasMaxLength(60);
            r.Property(x => x.Fuentes)
                .HasColumnName("FuentesJson")
                .HasConversion(
                    fuentes => JsonSerializer.Serialize(fuentes, JsonSerializerOptions.Default),
                    json => JsonSerializer.Deserialize<List<FuenteCitada>>(json, JsonSerializerOptions.Default) ?? new(),
                    new ValueComparer<IReadOnlyList<FuenteCitada>>(
                        (a, b) => a!.SequenceEqual(b!),
                        lista => lista.Aggregate(0, (hash, f) => HashCode.Combine(hash, f.GetHashCode())),
                        lista => lista.ToList()));
        });
    }

    private sealed class ConversorUtc() : ValueConverter<DateTime, DateTime>(
        valor => valor.ToUniversalTime(),
        valor => DateTime.SpecifyKind(valor, DateTimeKind.Utc));
}
