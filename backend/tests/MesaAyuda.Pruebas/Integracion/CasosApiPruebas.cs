using System.Net;
using System.Net.Http.Json;
using MesaAyuda.Aplicacion.Casos;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Casos;
using Microsoft.AspNetCore.Mvc;

namespace MesaAyuda.Pruebas.Integracion;

public sealed class CasosApiPruebas : IClassFixture<FabricaApi>
{
    private readonly FabricaApi _fabrica;

    public CasosApiPruebas(FabricaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Asistente.Caido = false;
    }

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<T>(FabricaApi.Json))!;

    private static async Task<CasoDetalleDto> CrearCaso(HttpClient cliente, string titulo = "No puedo anular una factura")
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/casos",
            new { titulo, descripcion = "La factura ya está validada y no permite cambios.", prioridad = "Alta" });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return await Leer<CasoDetalleDto>(respuesta);
    }

    private static Task<HttpResponseMessage> CambiarEstado(HttpClient cliente, Guid id, string estado) =>
        cliente.PatchAsJsonAsync($"/api/casos/{id}/estado", new { estado });

    [Fact]
    public async Task Sin_token_la_API_responde_401_con_ProblemDetails()
    {
        var respuesta = await _fabrica.CreateClient().GetAsync("/api/casos");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Login_con_password_incorrecta_responde_401()
    {
        var respuesta = await _fabrica.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = "cliente@mesaayuda.test", password = "incorrecta" });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Crear_caso_invalido_devuelve_400_con_errores_por_campo()
    {
        var cliente = await _fabrica.Cliente();

        var respuesta = await cliente.PostAsJsonAsync("/api/casos", new { titulo = "abc", descripcion = "", prioridad = "Alta" });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var problema = await Leer<ValidationProblemDetails>(respuesta);
        Assert.Contains("titulo", problema.Errors.Keys);
        Assert.Contains("descripcion", problema.Errors.Keys);
    }

    [Fact]
    public async Task El_cliente_solo_ve_sus_casos_y_el_analista_ve_todos()
    {
        var cliente = await _fabrica.Cliente();
        var otro = await _fabrica.OtroCliente();
        var analista = await _fabrica.Analista();
        var propio = await CrearCaso(cliente, "Caso del primer cliente");
        var ajeno = await CrearCaso(otro, "Caso del segundo cliente");

        var delCliente = await Leer<Paginado<CasoResumenDto>>(await cliente.GetAsync("/api/casos?tamano=50"));
        var delAnalista = await Leer<Paginado<CasoResumenDto>>(await analista.GetAsync("/api/casos?tamano=50"));

        Assert.Contains(delCliente.Elementos, c => c.Id == propio.Id);
        Assert.DoesNotContain(delCliente.Elementos, c => c.Id == ajeno.Id);
        Assert.Contains(delAnalista.Elementos, c => c.Id == propio.Id);
        Assert.Contains(delAnalista.Elementos, c => c.Id == ajeno.Id);
        // Un caso ajeno responde 404 (no 403) para no revelar su existencia.
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync($"/api/casos/{ajeno.Id}")).StatusCode);
    }

    [Fact]
    public async Task El_listado_pagina_y_filtra_por_estado()
    {
        var cliente = await _fabrica.OtroCliente();
        var analista = await _fabrica.Analista();
        var enProceso = await CrearCaso(cliente, "Caso que pasa a en proceso");
        await CrearCaso(cliente, "Caso que sigue abierto");
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstado(analista, enProceso.Id, "EnProceso")).StatusCode);

        var filtrado = await Leer<Paginado<CasoResumenDto>>(await analista.GetAsync("/api/casos?estado=EnProceso&tamano=50"));
        var pagina = await Leer<Paginado<CasoResumenDto>>(await analista.GetAsync("/api/casos?pagina=1&tamano=1"));

        Assert.Contains(filtrado.Elementos, c => c.Id == enProceso.Id);
        Assert.All(filtrado.Elementos, c => Assert.Equal(EstadoCaso.EnProceso, c.Estado));
        Assert.Single(pagina.Elementos);
        Assert.True(pagina.Total >= 2);
        Assert.Equal(HttpStatusCode.BadRequest, (await analista.GetAsync("/api/casos?tamano=500")).StatusCode);
    }

    [Fact]
    public async Task No_se_puede_cerrar_un_caso_sin_respuestas_y_si_con_una()
    {
        var cliente = await _fabrica.Cliente();
        var analista = await _fabrica.Analista();
        var caso = await CrearCaso(cliente);
        await CambiarEstado(analista, caso.Id, "EnProceso");
        await CambiarEstado(analista, caso.Id, "Resuelto");

        var sinRespuesta = await CambiarEstado(analista, caso.Id, "Cerrado");
        Assert.Equal(HttpStatusCode.Conflict, sinRespuesta.StatusCode);
        var problema = await Leer<ProblemDetails>(sinRespuesta);
        Assert.Equal("caso.cierre_sin_respuesta", problema.Extensions["codigo"]?.ToString());

        await analista.PostAsJsonAsync($"/api/casos/{caso.Id}/respuestas", new { texto = "Emite una nota de crédito." });
        var conRespuesta = await CambiarEstado(analista, caso.Id, "Cerrado");
        Assert.Equal(HttpStatusCode.OK, conRespuesta.StatusCode);
        Assert.Equal(EstadoCaso.Cerrado, (await Leer<CasoDetalleDto>(conRespuesta)).Estado);
    }

    [Fact]
    public async Task Saltar_estados_devuelve_409_y_el_cliente_no_puede_cambiar_estado()
    {
        var cliente = await _fabrica.Cliente();
        var analista = await _fabrica.Analista();
        var caso = await CrearCaso(cliente);

        Assert.Equal(HttpStatusCode.Conflict, (await CambiarEstado(analista, caso.Id, "Resuelto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CambiarEstado(cliente, caso.Id, "EnProceso")).StatusCode);
    }

    [Fact]
    public async Task La_sugerencia_de_IA_se_guarda_con_fuentes_y_el_cliente_solo_la_ve_tras_aprobarla()
    {
        var cliente = await _fabrica.Cliente();
        var analista = await _fabrica.Analista();
        var caso = await CrearCaso(cliente);

        // El cliente no puede pedir ni aprobar sugerencias.
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync($"/api/casos/{caso.Id}/sugerencia", null)).StatusCode);

        var respuesta = await analista.PostAsync($"/api/casos/{caso.Id}/sugerencia", null);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var sugerencia = await Leer<RespuestaDto>(respuesta);
        Assert.Equal(TipoAutor.IA, sugerencia.TipoAutor);
        Assert.Equal(EstadoRespuesta.Sugerida, sugerencia.Estado);
        Assert.Equal("03-notas-de-credito-y-reembolsos.md", Assert.Single(sugerencia.Fuentes).Documento);

        // Persistida y visible para el analista; invisible para el cliente.
        Assert.Contains((await Leer<CasoDetalleDto>(await analista.GetAsync($"/api/casos/{caso.Id}"))).Respuestas, r => r.Id == sugerencia.Id);
        Assert.Empty((await Leer<CasoDetalleDto>(await cliente.GetAsync($"/api/casos/{caso.Id}"))).Respuestas);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await cliente.PostAsJsonAsync($"/api/casos/{caso.Id}/respuestas/{sugerencia.Id}/aprobar", new { })).StatusCode);

        var aprobada = await Leer<RespuestaDto>(await analista.PostAsJsonAsync(
            $"/api/casos/{caso.Id}/respuestas/{sugerencia.Id}/aprobar", new { texto = "Emite una nota de crédito desde la factura (revisado)." }));
        Assert.Equal(EstadoRespuesta.Publicada, aprobada.Estado);
        Assert.True(aprobada.EditadaPorAnalista);

        var visto = Assert.Single((await Leer<CasoDetalleDto>(await cliente.GetAsync($"/api/casos/{caso.Id}"))).Respuestas);
        Assert.Equal("Emite una nota de crédito desde la factura (revisado).", visto.Texto);
        Assert.Single(visto.Fuentes);
    }

    [Fact]
    public async Task Si_el_servicio_de_IA_no_esta_disponible_la_API_responde_503_controlado()
    {
        var cliente = await _fabrica.Cliente();
        var analista = await _fabrica.Analista();
        var caso = await CrearCaso(cliente);
        _fabrica.Asistente.Caido = true;

        var respuesta = await analista.PostAsync($"/api/casos/{caso.Id}/sugerencia", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.True(respuesta.Headers.Contains("Retry-After"));
        // No quedó ninguna respuesta a medias.
        Assert.Empty((await Leer<CasoDetalleDto>(await analista.GetAsync($"/api/casos/{caso.Id}"))).Respuestas);
    }

    [Fact]
    public async Task El_streaming_emite_fuentes_tokens_y_guarda_la_sugerencia()
    {
        var cliente = await _fabrica.Cliente();
        var analista = await _fabrica.Analista();
        var caso = await CrearCaso(cliente);

        var respuesta = await analista.PostAsync($"/api/casos/{caso.Id}/sugerencia/stream", null);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal("text/event-stream", respuesta.Content.Headers.ContentType?.MediaType);
        var eventos = cuerpo.Split('\n').Where(l => l.StartsWith("event: ")).Select(l => l[7..]).ToList();
        Assert.Equal("fuentes", eventos.First());
        Assert.Contains("token", eventos);
        Assert.Equal("guardada", eventos.Last());
        Assert.Single((await Leer<CasoDetalleDto>(await analista.GetAsync($"/api/casos/{caso.Id}"))).Respuestas);
    }

    [Fact]
    public async Task Eliminar_solo_aplica_a_casos_abiertos_sin_respuestas()
    {
        var cliente = await _fabrica.Cliente();
        var borrable = await CrearCaso(cliente, "Caso creado por error");
        var conRespuesta = await CrearCaso(cliente, "Caso con conversación");
        await cliente.PostAsJsonAsync($"/api/casos/{conRespuesta.Id}/respuestas", new { texto = "Agrego más contexto." });

        Assert.Equal(HttpStatusCode.NoContent, (await cliente.DeleteAsync($"/api/casos/{borrable.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync($"/api/casos/{borrable.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.DeleteAsync($"/api/casos/{conRespuesta.Id}")).StatusCode);
    }

    [Fact]
    public async Task Health_y_swagger_son_publicos()
    {
        var anonimo = _fabrica.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }
}
