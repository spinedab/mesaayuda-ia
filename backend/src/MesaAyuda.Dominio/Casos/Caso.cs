using MesaAyuda.Dominio.Comun;

namespace MesaAyuda.Dominio.Casos;

/// <summary>Raíz de agregado. Todas las reglas de negocio de casos y respuestas viven aquí.</summary>
public sealed class Caso
{
    private readonly List<Respuesta> _respuestas = [];

    private Caso() { } // EF Core

    public Caso(string titulo, string descripcion, Prioridad prioridad, Guid clienteId, DateTime fechaCreacion)
    {
        Id = Guid.NewGuid();
        Titulo = titulo.Trim();
        Descripcion = descripcion.Trim();
        Prioridad = prioridad;
        ClienteId = clienteId;
        Estado = EstadoCaso.Abierto;
        FechaCreacion = fechaCreacion;
    }

    public Guid Id { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string Descripcion { get; private set; } = string.Empty;
    public Prioridad Prioridad { get; private set; }
    public EstadoCaso Estado { get; private set; }
    public DateTime FechaCreacion { get; private set; }
    public Guid ClienteId { get; private set; }
    public IReadOnlyCollection<Respuesta> Respuestas => _respuestas;

    public bool TieneRespuestaPublicada => _respuestas.Any(r => r.Estado == EstadoRespuesta.Publicada);

    /// <summary>Texto que se envía al asistente: lo que el cliente escribió.</summary>
    public string PreguntaParaAsistente => $"{Titulo}. {Descripcion}";

    public void Editar(string titulo, string descripcion, Prioridad prioridad)
    {
        ExigirAbierto("editar");
        Titulo = titulo.Trim();
        Descripcion = descripcion.Trim();
        Prioridad = prioridad;
    }

    /// <summary>
    /// Avanza el caso exactamente un paso en el flujo. No se permiten saltos ni retrocesos,
    /// y no se puede cerrar sin al menos una respuesta publicada al cliente.
    /// </summary>
    public void CambiarEstado(EstadoCaso nuevo)
    {
        if (nuevo == Estado)
            throw new ReglaDeNegocioException("caso.estado_sin_cambio", $"El caso ya está en estado {Estado}.");
        if ((int)nuevo != (int)Estado + 1)
            throw new ReglaDeNegocioException("caso.transicion_invalida",
                $"Transición no permitida: {Estado} → {nuevo}. El flujo es Abierto → EnProceso → Resuelto → Cerrado.");
        if (nuevo == EstadoCaso.Cerrado && !TieneRespuestaPublicada)
            throw new ReglaDeNegocioException("caso.cierre_sin_respuesta",
                "No se puede cerrar un caso sin al menos una respuesta publicada.");
        Estado = nuevo;
    }

    public Respuesta AgregarRespuestaHumana(string texto, Guid autorId, string autorNombre, DateTime fecha)
    {
        ExigirAbierto("responder");
        var respuesta = Respuesta.Humana(Id, texto, autorId, autorNombre, fecha);
        _respuestas.Add(respuesta);
        return respuesta;
    }

    public Respuesta RegistrarSugerenciaIa(string texto, IReadOnlyList<FuenteCitada> fuentes, bool anclada,
        string? motivo, int tokens, string modelo, DateTime fecha)
    {
        ExigirAbierto("pedir sugerencias para");
        var respuesta = Respuesta.SugeridaPorIa(Id, texto, fuentes, anclada, motivo, tokens, modelo, fecha);
        _respuestas.Add(respuesta);
        return respuesta;
    }

    public Respuesta AprobarSugerencia(Guid respuestaId, Guid analistaId, string? textoEditado, DateTime fecha)
    {
        ExigirAbierto("publicar respuestas en");
        var respuesta = BuscarRespuesta(respuestaId);
        respuesta.Aprobar(analistaId, textoEditado, fecha);
        return respuesta;
    }

    public Respuesta DescartarSugerencia(Guid respuestaId)
    {
        var respuesta = BuscarRespuesta(respuestaId);
        respuesta.Descartar();
        return respuesta;
    }

    public void ExigirEliminable()
    {
        if (Estado != EstadoCaso.Abierto || _respuestas.Count > 0)
            throw new ReglaDeNegocioException("caso.no_eliminable",
                "Solo se pueden eliminar casos abiertos y sin respuestas.");
    }

    private Respuesta BuscarRespuesta(Guid respuestaId) =>
        _respuestas.FirstOrDefault(r => r.Id == respuestaId)
        ?? throw new ReglaDeNegocioException("respuesta.no_encontrada", "La respuesta no pertenece a este caso.");

    private void ExigirAbierto(string accion)
    {
        if (Estado == EstadoCaso.Cerrado)
            throw new ReglaDeNegocioException("caso.cerrado", $"No se puede {accion} un caso cerrado.");
    }
}
