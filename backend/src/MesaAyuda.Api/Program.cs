using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using MesaAyuda.Api.Infraestructura;
using MesaAyuda.Aplicacion;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Infraestructura;
using MesaAyuda.Infraestructura.Persistencia;
using MesaAyuda.Infraestructura.Seguridad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// ---------- Logging estructurado (JSON, una línea por evento, con traceId en el scope) ----------
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.IncludeScopes = true;
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
});

// ---------- Capas ----------
builder.Services.AgregarAplicacion();
builder.Services.AgregarInfraestructura(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActual>();

// ---------- API ----------
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = contexto =>
{
    contexto.ProblemDetails.Instance = $"{contexto.HttpContext.Request.Method} {contexto.HttpContext.Request.Path}";
    contexto.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? contexto.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<ManejadorGlobalDeExcepciones>();

// ---------- Autenticación JWT ----------
var jwt = builder.Configuration.GetSection(OpcionesJwt.Seccion).Get<OpcionesJwt>() ?? new OpcionesJwt();
if (jwt.Clave.Length < 32)
{
    if (builder.Environment.IsProduction())
        throw new InvalidOperationException("Configura Jwt__Clave (mínimo 32 caracteres) por variable de entorno.");
    // Solo desarrollo/pruebas: clave efímera para no versionar secretos. Los tokens caducan al reiniciar.
    jwt.Clave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    builder.Configuration[$"{OpcionesJwt.Seccion}:Clave"] = jwt.Clave;
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // conserva "sub", "name" y "role" tal como vienen en el token
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Emisor,
            ValidAudience = jwt.Audiencia,
            IssuerSigningKey = jwt.ClaveDeFirma(),
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorizationBuilder()
    // Todo exige autenticación salvo lo marcado con [AllowAnonymous].
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// ---------- Control de costos: límite de llamadas a la IA por usuario ----------
var porMinuto = builder.Configuration.GetValue("LimiteIa:PeticionesPorMinuto", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(Program.PoliticaIa, contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.User.FindFirst("sub")?.Value ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1) }));
    o.OnRejected = async (contexto, ct) =>
    {
        contexto.HttpContext.Response.Headers.RetryAfter = "60";
        await contexto.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new()
        {
            HttpContext = contexto.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Demasiadas solicitudes al asistente",
                Detail = $"El límite es de {porMinuto} sugerencias por minuto. Intenta de nuevo en un momento.",
            },
        });
    };
});

// ---------- CORS para el portal Angular ----------
var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? ["http://localhost:4200"];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origenes).AllowAnyHeader().AllowAnyMethod()));

// ---------- Swagger / OpenAPI ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MesaAyuda IA – API de casos",
        Version = "v1",
        Description = "Casos de soporte, respuestas y sugerencias del asistente RAG. "
            + "Autentícate en /api/auth/login y usa el botón Authorize con el token.",
    });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token JWT devuelto por POST /api/auth/login",
    });
    o.AddSecurityRequirement(documento => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", documento)] = [],
    });
    foreach (var xml in Directory.EnumerateFiles(AppContext.BaseDirectory, "MesaAyuda.*.xml"))
        o.IncludeXmlComments(xml);
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // 401/403/404 sin cuerpo también salen como ProblemDetails

// Devuelve el id de traza para que soporte pueda correlacionar con los logs de la API y del RAG.
app.Use(async (contexto, siguiente) =>
{
    contexto.Response.Headers["X-Correlation-Id"] = Activity.Current?.TraceId.ToString() ?? contexto.TraceIdentifier;
    await siguiente(contexto);
});

app.UseSwagger();
app.UseSwaggerUI(o => o.DocumentTitle = "MesaAyuda IA – API");

app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

// /health: el proceso responde (liveness). /health/ready: base de datos y servicio RAG (readiness).
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = chequeo => chequeo.Tags.Contains("listo"),
    ResponseWriter = async (contexto, informe) =>
    {
        contexto.Response.ContentType = "application/json";
        await contexto.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            estado = informe.Status.ToString(),
            chequeos = informe.Entries.Select(e => new
            {
                nombre = e.Key,
                estado = e.Value.Status.ToString(),
                descripcion = e.Value.Description,
                ms = (int)e.Value.Duration.TotalMilliseconds,
            }),
        }));
    },
}).AllowAnonymous();

app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();

if (app.Configuration.GetValue("BaseDeDatos:InicializarAlArrancar", true))
{
    using var alcance = app.Services.CreateScope();
    await alcance.ServiceProvider.GetRequiredService<InicializadorBaseDeDatos>().Inicializar();
}

await app.RunAsync();

/// <summary>Punto de entrada; parcial y público para las pruebas de integración.</summary>
public partial class Program
{
    public const string PoliticaIa = "ia";
}
