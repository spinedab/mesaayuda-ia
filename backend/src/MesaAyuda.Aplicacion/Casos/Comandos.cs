using FluentValidation;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Casos;

namespace MesaAyuda.Aplicacion.Casos;

// ---------- Crear ----------
public sealed record CrearCasoComando(string Titulo, string Descripcion, Prioridad Prioridad) : IComando<CasoDetalleDto>;

internal sealed class CrearCasoValidador : AbstractValidator<CrearCasoComando>
{
    public CrearCasoValidador()
    {
        RuleFor(c => c.Titulo).NotEmpty().WithMessage("El título es obligatorio.")
            .Length(5, 120).WithMessage("El título debe tener entre 5 y 120 caracteres.");
        RuleFor(c => c.Descripcion).NotEmpty().WithMessage("La descripción es obligatoria.")
            .Length(10, 2000).WithMessage("La descripción debe tener entre 10 y 2000 caracteres.");
        RuleFor(c => c.Prioridad).IsInEnum().WithMessage("Prioridad desconocida.");
    }
}

internal sealed class CrearCasoManejador(
    ICasoRepositorio casos, IUnidadDeTrabajo unidad, IUsuarioActual usuario, TimeProvider reloj)
    : IManejador<CrearCasoComando, CasoDetalleDto>
{
    public async Task<CasoDetalleDto> Manejar(CrearCasoComando comando, CancellationToken ct)
    {
        var caso = new Caso(comando.Titulo, comando.Descripcion, comando.Prioridad, usuario.Id,
            reloj.GetUtcNow().UtcDateTime);
        casos.Agregar(caso);
        await unidad.GuardarCambios(ct);
        return caso.ADetalle(usuario, usuario.Nombre);
    }
}

// ---------- Actualizar ----------
public sealed record ActualizarCasoComando(Guid Id, string Titulo, string Descripcion, Prioridad Prioridad)
    : IComando<CasoDetalleDto>;

internal sealed class ActualizarCasoValidador : AbstractValidator<ActualizarCasoComando>
{
    public ActualizarCasoValidador()
    {
        RuleFor(c => c.Titulo).NotEmpty().Length(5, 120).WithMessage("El título debe tener entre 5 y 120 caracteres.");
        RuleFor(c => c.Descripcion).NotEmpty().Length(10, 2000)
            .WithMessage("La descripción debe tener entre 10 y 2000 caracteres.");
        RuleFor(c => c.Prioridad).IsInEnum().WithMessage("Prioridad desconocida.");
    }
}

internal sealed class ActualizarCasoManejador(
    ICasoRepositorio casos, IUsuarioRepositorio usuarios, IUnidadDeTrabajo unidad, IUsuarioActual usuario)
    : IManejador<ActualizarCasoComando, CasoDetalleDto>
{
    public async Task<CasoDetalleDto> Manejar(ActualizarCasoComando comando, CancellationToken ct)
    {
        var caso = await casos.ObtenerVisible(comando.Id, usuario, ct);
        caso.Editar(comando.Titulo, comando.Descripcion, comando.Prioridad);
        await unidad.GuardarCambios(ct);
        return caso.ADetalle(usuario, await usuarios.NombreDe(caso.ClienteId, ct));
    }
}

// ---------- Eliminar ----------
public sealed record EliminarCasoComando(Guid Id) : IComando<bool>;

internal sealed class EliminarCasoManejador(ICasoRepositorio casos, IUnidadDeTrabajo unidad, IUsuarioActual usuario)
    : IManejador<EliminarCasoComando, bool>
{
    public async Task<bool> Manejar(EliminarCasoComando comando, CancellationToken ct)
    {
        var caso = await casos.ObtenerVisible(comando.Id, usuario, ct);
        caso.ExigirEliminable();
        casos.Eliminar(caso);
        await unidad.GuardarCambios(ct);
        return true;
    }
}

// ---------- Cambiar estado ----------
public sealed record CambiarEstadoComando(Guid Id, EstadoCaso Estado) : IComando<CasoDetalleDto>;

internal sealed class CambiarEstadoValidador : AbstractValidator<CambiarEstadoComando>
{
    public CambiarEstadoValidador() =>
        RuleFor(c => c.Estado).IsInEnum().WithMessage("Estado desconocido.");
}

internal sealed class CambiarEstadoManejador(
    ICasoRepositorio casos, IUsuarioRepositorio usuarios, IUnidadDeTrabajo unidad, IUsuarioActual usuario)
    : IManejador<CambiarEstadoComando, CasoDetalleDto>
{
    public async Task<CasoDetalleDto> Manejar(CambiarEstadoComando comando, CancellationToken ct)
    {
        usuario.ExigirAnalista("cambiar el estado de un caso");
        var caso = await casos.ObtenerVisible(comando.Id, usuario, ct);
        caso.CambiarEstado(comando.Estado); // las reglas del flujo viven en el dominio
        await unidad.GuardarCambios(ct);
        return caso.ADetalle(usuario, await usuarios.NombreDe(caso.ClienteId, ct));
    }
}

// ---------- Responder (humano) ----------
public sealed record AgregarRespuestaComando(Guid CasoId, string Texto) : IComando<RespuestaDto>;

internal sealed class AgregarRespuestaValidador : AbstractValidator<AgregarRespuestaComando>
{
    public AgregarRespuestaValidador() =>
        RuleFor(c => c.Texto).NotEmpty().WithMessage("La respuesta no puede estar vacía.")
            .MaximumLength(4000).WithMessage("La respuesta no puede superar 4000 caracteres.");
}

internal sealed class AgregarRespuestaManejador(
    ICasoRepositorio casos, IUnidadDeTrabajo unidad, IUsuarioActual usuario, TimeProvider reloj)
    : IManejador<AgregarRespuestaComando, RespuestaDto>
{
    public async Task<RespuestaDto> Manejar(AgregarRespuestaComando comando, CancellationToken ct)
    {
        var caso = await casos.ObtenerVisible(comando.CasoId, usuario, ct);
        var respuesta = caso.AgregarRespuestaHumana(comando.Texto, usuario.Id, usuario.Nombre,
            reloj.GetUtcNow().UtcDateTime);
        await unidad.GuardarCambios(ct);
        return respuesta.ADto();
    }
}
