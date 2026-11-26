using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Autenticacion;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Casos;
using MesaAyuda.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MesaAyuda.Pruebas.Integracion;

/// <summary>Asistente falso: permite probar la API sin el servicio Python y simular su caída.</summary>
public sealed class AsistenteFalso : IAsistenteIa
{
    public bool Caido { get; set; }
    public int Llamadas { get; private set; }

    private static readonly SugerenciaIa Sugerencia = new(
        "Emite una nota de crédito desde la factura [1].",
        [new FuenteCitada("03-notas-de-credito-y-reembolsos.md", "Notas de crédito", null, "Emitir una nota de crédito…", 0.71, true)],
        1200, true, null, "falso");

    public Task<SugerenciaIa> Sugerir(string pregunta, Guid casoId, CancellationToken ct)
    {
        Llamadas++;
        return Caido
            ? throw new ServicioIaNoDisponibleException("El asistente de IA no está disponible en este momento.")
            : Task.FromResult(Sugerencia);
    }

    public async IAsyncEnumerable<EventoAsistente> SugerirEnStreaming(
        string pregunta, Guid casoId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        Llamadas++;
        if (Caido)
            throw new ServicioIaNoDisponibleException("El asistente de IA no está disponible en este momento.");
        yield return new EventoAsistente.Fuentes(Sugerencia.Fuentes);
        foreach (var palabra in Sugerencia.Texto.Split(' '))
        {
            await Task.Yield();
            yield return new EventoAsistente.Token(palabra + " ");
        }
        yield return new EventoAsistente.Fin(Sugerencia);
    }
}

/// <summary>API real en memoria: mismas capas, SQLite en memoria (con migraciones) y asistente falso.</summary>
public sealed class FabricaApi : WebApplicationFactory<Program>
{
    public const string Password = "Prueba123*";
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");

    public AsistenteFalso Asistente { get; } = new();

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _conexion.Open(); // la base en memoria vive mientras la conexión esté abierta
        builder.UseEnvironment("Testing");
        builder.UseSetting("Semilla:Password", Password);
        builder.UseSetting("LimiteIa:PeticionesPorMinuto", "1000");
        builder.ConfigureServices(servicios =>
        {
            servicios.RemoveAll<DbContextOptions<MesaAyudaDbContext>>();
            servicios.RemoveAll<IDbContextOptionsConfiguration<MesaAyudaDbContext>>();
            servicios.AddDbContext<MesaAyudaDbContext>(o => o.UseSqlite(_conexion));
            servicios.RemoveAll<IAsistenteIa>();
            servicios.AddSingleton<IAsistenteIa>(Asistente);
        });
    }

    public async Task<HttpClient> ClienteComo(string email)
    {
        var cliente = CreateClient();
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        respuesta.EnsureSuccessStatusCode();
        var sesion = await respuesta.Content.ReadFromJsonAsync<SesionDto>(Json);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion!.Token);
        return cliente;
    }

    public Task<HttpClient> Analista() => ClienteComo("analista@mesaayuda.test");
    public Task<HttpClient> Cliente() => ClienteComo("cliente@mesaayuda.test");
    public Task<HttpClient> OtroCliente() => ClienteComo("cliente2@mesaayuda.test");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _conexion.Dispose();
    }
}
