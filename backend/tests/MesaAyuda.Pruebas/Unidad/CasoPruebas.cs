using MesaAyuda.Dominio.Casos;
using MesaAyuda.Dominio.Comun;

namespace MesaAyuda.Pruebas.Unidad;

public class CasoPruebas
{
    private static readonly DateTime Ahora = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Cliente = Guid.NewGuid();
    private static readonly Guid Analista = Guid.NewGuid();

    private static Caso NuevoCaso() =>
        new("No puedo anular una factura", "La factura ya está validada y no deja editar.", Prioridad.Alta, Cliente, Ahora);

    private static Caso CasoEn(EstadoCaso estado)
    {
        var caso = NuevoCaso();
        caso.AgregarRespuestaHumana("Emite una nota de crédito.", Analista, "Ana", Ahora);
        for (var siguiente = EstadoCaso.EnProceso; siguiente <= estado; siguiente++)
            caso.CambiarEstado(siguiente);
        return caso;
    }

    [Fact]
    public void Un_caso_nuevo_nace_abierto_y_sin_respuestas()
    {
        var caso = NuevoCaso();

        Assert.Equal(EstadoCaso.Abierto, caso.Estado);
        Assert.Empty(caso.Respuestas);
        Assert.Equal(Ahora, caso.FechaCreacion);
    }

    [Fact]
    public void El_flujo_completo_avanza_paso_a_paso_cuando_hay_respuesta()
    {
        var caso = NuevoCaso();
        caso.AgregarRespuestaHumana("Emite una nota de crédito.", Analista, "Ana", Ahora);

        caso.CambiarEstado(EstadoCaso.EnProceso);
        caso.CambiarEstado(EstadoCaso.Resuelto);
        caso.CambiarEstado(EstadoCaso.Cerrado);

        Assert.Equal(EstadoCaso.Cerrado, caso.Estado);
    }

    [Theory]
    [InlineData(EstadoCaso.Abierto, EstadoCaso.Resuelto)]   // salto
    [InlineData(EstadoCaso.Abierto, EstadoCaso.Cerrado)]    // salto
    [InlineData(EstadoCaso.EnProceso, EstadoCaso.Cerrado)]  // salto
    [InlineData(EstadoCaso.EnProceso, EstadoCaso.Abierto)]  // retroceso
    [InlineData(EstadoCaso.Resuelto, EstadoCaso.EnProceso)] // retroceso
    [InlineData(EstadoCaso.Cerrado, EstadoCaso.Resuelto)]   // reapertura
    public void No_se_permiten_saltos_ni_retrocesos(EstadoCaso origen, EstadoCaso destino)
    {
        var caso = CasoEn(origen);

        var error = Assert.Throws<ReglaDeNegocioException>(() => caso.CambiarEstado(destino));

        Assert.Equal("caso.transicion_invalida", error.Codigo);
        Assert.Equal(origen, caso.Estado);
    }

    [Fact]
    public void Cambiar_al_mismo_estado_es_un_error()
    {
        var caso = NuevoCaso();

        var error = Assert.Throws<ReglaDeNegocioException>(() => caso.CambiarEstado(EstadoCaso.Abierto));

        Assert.Equal("caso.estado_sin_cambio", error.Codigo);
    }

    [Fact]
    public void No_se_puede_cerrar_sin_al_menos_una_respuesta()
    {
        var caso = NuevoCaso();
        caso.CambiarEstado(EstadoCaso.EnProceso);
        caso.CambiarEstado(EstadoCaso.Resuelto);

        var error = Assert.Throws<ReglaDeNegocioException>(() => caso.CambiarEstado(EstadoCaso.Cerrado));

        Assert.Equal("caso.cierre_sin_respuesta", error.Codigo);
        Assert.Equal(EstadoCaso.Resuelto, caso.Estado);
    }

    [Fact]
    public void Una_sugerencia_de_IA_sin_aprobar_no_cuenta_como_respuesta_para_cerrar()
    {
        var caso = NuevoCaso();
        caso.RegistrarSugerenciaIa("Emite una nota de crédito [1].", [], true, null, 100, "mock", Ahora);
        caso.CambiarEstado(EstadoCaso.EnProceso);
        caso.CambiarEstado(EstadoCaso.Resuelto);

        Assert.Throws<ReglaDeNegocioException>(() => caso.CambiarEstado(EstadoCaso.Cerrado));
    }

    [Fact]
    public void Aprobar_una_sugerencia_la_publica_y_permite_cerrar()
    {
        var caso = NuevoCaso();
        var sugerencia = caso.RegistrarSugerenciaIa("Emite una nota de crédito [1].",
            [new FuenteCitada("03-notas.md", "Notas de crédito", null, "…", 0.71, true)], true, null, 100, "mock", Ahora);
        Assert.Equal(EstadoRespuesta.Sugerida, sugerencia.Estado);
        Assert.False(caso.TieneRespuestaPublicada);

        caso.AprobarSugerencia(sugerencia.Id, Analista, null, Ahora.AddMinutes(5));
        caso.CambiarEstado(EstadoCaso.EnProceso);
        caso.CambiarEstado(EstadoCaso.Resuelto);
        caso.CambiarEstado(EstadoCaso.Cerrado);

        Assert.Equal(EstadoRespuesta.Publicada, sugerencia.Estado);
        Assert.Equal(Analista, sugerencia.AprobadaPorId);
        Assert.False(sugerencia.EditadaPorAnalista);
        Assert.Single(sugerencia.Fuentes);
        Assert.Equal(EstadoCaso.Cerrado, caso.Estado);
    }

    [Fact]
    public void Aprobar_con_texto_editado_conserva_la_autoria_de_IA_y_marca_la_edicion()
    {
        var caso = NuevoCaso();
        var sugerencia = caso.RegistrarSugerenciaIa("Borrador de la IA", [], true, null, 50, "mock", Ahora);

        caso.AprobarSugerencia(sugerencia.Id, Analista, "  Texto corregido por el analista  ", Ahora);

        Assert.Equal("Texto corregido por el analista", sugerencia.Texto);
        Assert.True(sugerencia.EditadaPorAnalista);
        Assert.Equal(TipoAutor.IA, sugerencia.TipoAutor);
    }

    [Fact]
    public void No_se_puede_aprobar_dos_veces_ni_aprobar_una_respuesta_humana()
    {
        var caso = NuevoCaso();
        var sugerencia = caso.RegistrarSugerenciaIa("Borrador", [], true, null, 50, "mock", Ahora);
        var humana = caso.AgregarRespuestaHumana("Respuesta manual", Analista, "Ana", Ahora);
        caso.AprobarSugerencia(sugerencia.Id, Analista, null, Ahora);

        Assert.Throws<ReglaDeNegocioException>(() => caso.AprobarSugerencia(sugerencia.Id, Analista, null, Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => caso.AprobarSugerencia(humana.Id, Analista, null, Ahora));
    }

    [Fact]
    public void Una_sugerencia_descartada_no_se_puede_aprobar()
    {
        var caso = NuevoCaso();
        var sugerencia = caso.RegistrarSugerenciaIa("Borrador", [], false, "sin_citas", 50, "mock", Ahora);

        caso.DescartarSugerencia(sugerencia.Id);

        Assert.Equal(EstadoRespuesta.Descartada, sugerencia.Estado);
        Assert.Throws<ReglaDeNegocioException>(() => caso.AprobarSugerencia(sugerencia.Id, Analista, null, Ahora));
    }

    [Fact]
    public void Un_caso_cerrado_no_admite_respuestas_ni_ediciones()
    {
        var caso = CasoEn(EstadoCaso.Cerrado);

        Assert.Throws<ReglaDeNegocioException>(() => caso.AgregarRespuestaHumana("Tarde", Analista, "Ana", Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => caso.Editar("Otro título", "Otra descripción larga", Prioridad.Baja));
        Assert.Throws<ReglaDeNegocioException>(() => caso.RegistrarSugerenciaIa("x", [], true, null, 1, "mock", Ahora));
    }

    [Fact]
    public void Solo_se_elimina_un_caso_abierto_y_sin_respuestas()
    {
        NuevoCaso().ExigirEliminable();

        var conRespuesta = NuevoCaso();
        conRespuesta.AgregarRespuestaHumana("Hola", Analista, "Ana", Ahora);
        Assert.Throws<ReglaDeNegocioException>(conRespuesta.ExigirEliminable);

        var enProceso = NuevoCaso();
        enProceso.CambiarEstado(EstadoCaso.EnProceso);
        Assert.Throws<ReglaDeNegocioException>(enProceso.ExigirEliminable);
    }
}
