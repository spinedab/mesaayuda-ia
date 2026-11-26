using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Casos;
using MesaAyuda.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MesaAyuda.Infraestructura.Persistencia;

/// <summary>Aplica migraciones y crea los usuarios y casos de demostración si la base está vacía.</summary>
public sealed class InicializadorBaseDeDatos(
    MesaAyudaDbContext db, IHasherPassword hasher, IConfiguration configuracion, TimeProvider reloj,
    ILogger<InicializadorBaseDeDatos> logger)
{
    public static readonly Guid IdAnalista = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid IdCliente = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid IdCliente2 = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public async Task Inicializar(CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);
        if (await db.Usuarios.AnyAsync(ct))
            return;

        // Contraseña de los usuarios demo: configurable por entorno, nunca una credencial real.
        var password = configuracion["Semilla:Password"] ?? "Demo123*";
        Usuario[] usuarios =
        [
            new(IdAnalista, "Ana Analista", "analista@mesaayuda.test", Roles.Analista),
            new(IdCliente, "Carlos Cliente", "cliente@mesaayuda.test", Roles.Cliente),
            new(IdCliente2, "Carla Cliente", "cliente2@mesaayuda.test", Roles.Cliente),
        ];
        foreach (var usuario in usuarios)
            usuario.EstablecerHashPassword(hasher.Hashear(usuario, password));
        db.Usuarios.AddRange(usuarios);

        var ahora = reloj.GetUtcNow().UtcDateTime;
        db.Casos.AddRange(
            new Caso("No puedo anular una factura validada",
                "Validé una factura con el valor equivocado y el sistema no me deja editarla. ¿Cómo la anulo?",
                Prioridad.Alta, IdCliente, ahora.AddHours(-5)),
            new Caso("El cierre del año fiscal no cuadra",
                "Al cerrar el año fiscal los saldos no coinciden con el banco. ¿Qué debo revisar antes del cierre?",
                Prioridad.Critica, IdCliente, ahora.AddHours(-3)),
            new Caso("¿Cómo registro un pago parcial?",
                "Un cliente me pagó solo la mitad de la factura. ¿Cómo registro ese pago parcial?",
                Prioridad.Media, IdCliente2, ahora.AddHours(-1)));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Base de datos inicializada con {Usuarios} usuarios de demostración", usuarios.Length);
    }
}
