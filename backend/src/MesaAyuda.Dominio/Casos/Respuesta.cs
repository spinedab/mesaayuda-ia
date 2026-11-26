using MesaAyuda.Dominio.Comun;

namespace MesaAyuda.Dominio.Casos;

public sealed class Respuesta
{
    private Respuesta() { } // EF Core

    private Respuesta(Guid casoId, string texto, TipoAutor tipoAutor, Guid? autorId, string autorNombre,
        EstadoRespuesta estado, IReadOnlyList<FuenteCitada> fuentes, DateTime fecha)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ReglaDeNegocioException("respuesta.vacia", "La respuesta no puede estar vacía.");
        Id = Guid.NewGuid();
        CasoId = casoId;
        Texto = texto.Trim();
        TipoAutor = tipoAutor;
        AutorId = autorId;
        AutorNombre = autorNombre;
        Estado = estado;
        Fuentes = fuentes;
        Fecha = fecha;
    }

    public Guid Id { get; private set; }
    public Guid CasoId { get; private set; }
    public string Texto { get; private set; } = string.Empty;
    public TipoAutor TipoAutor { get; private set; }
    public Guid? AutorId { get; private set; }
    public string AutorNombre { get; private set; } = string.Empty;
    public EstadoRespuesta Estado { get; private set; }
    public IReadOnlyList<FuenteCitada> Fuentes { get; private set; } = [];
    public DateTime Fecha { get; private set; }

    // Trazabilidad de la IA
    public bool? Anclada { get; private set; }
    public string? MotivoIa { get; private set; }
    public int TokensUsados { get; private set; }
    public Guid? AprobadaPorId { get; private set; }
    public DateTime? FechaPublicacion { get; private set; }
    public bool EditadaPorAnalista { get; private set; }

    internal static Respuesta Humana(Guid casoId, string texto, Guid autorId, string autorNombre, DateTime fecha) =>
        new(casoId, texto, TipoAutor.Humano, autorId, autorNombre, EstadoRespuesta.Publicada, [], fecha)
        {
            FechaPublicacion = fecha,
        };

    internal static Respuesta SugeridaPorIa(Guid casoId, string texto, IReadOnlyList<FuenteCitada> fuentes,
        bool anclada, string? motivo, int tokens, string modelo, DateTime fecha) =>
        new(casoId, texto, TipoAutor.IA, null, $"Asistente IA ({modelo})", EstadoRespuesta.Sugerida, fuentes, fecha)
        {
            Anclada = anclada,
            MotivoIa = motivo,
            TokensUsados = tokens,
        };

    /// <summary>El analista publica la sugerencia, opcionalmente con el texto corregido.</summary>
    internal void Aprobar(Guid analistaId, string? textoEditado, DateTime fecha)
    {
        if (TipoAutor != TipoAutor.IA || Estado != EstadoRespuesta.Sugerida)
            throw new ReglaDeNegocioException("respuesta.no_aprobable",
                "Solo se pueden aprobar sugerencias de IA pendientes de revisión.");
        if (!string.IsNullOrWhiteSpace(textoEditado) && textoEditado.Trim() != Texto)
        {
            Texto = textoEditado.Trim();
            EditadaPorAnalista = true;
        }
        Estado = EstadoRespuesta.Publicada;
        AprobadaPorId = analistaId;
        FechaPublicacion = fecha;
    }

    internal void Descartar()
    {
        if (TipoAutor != TipoAutor.IA || Estado != EstadoRespuesta.Sugerida)
            throw new ReglaDeNegocioException("respuesta.no_descartable",
                "Solo se pueden descartar sugerencias de IA pendientes de revisión.");
        Estado = EstadoRespuesta.Descartada;
    }
}
