using FluentValidation;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Comun;
using MesaAyuda.Dominio.Casos;

namespace MesaAyuda.Aplicacion.Casos;

// ---------- Listar ----------
public sealed record ListarCasosConsulta(int Pagina = 1, int Tamano = 10, EstadoCaso? Estado = null)
    : IConsulta<Paginado<CasoResumenDto>>;

internal sealed class ListarCasosValidador : AbstractValidator<ListarCasosConsulta>
{
    public ListarCasosValidador()
    {
        RuleFor(c => c.Pagina).GreaterThanOrEqualTo(1).WithMessage("La página debe ser 1 o mayor.");
        RuleFor(c => c.Tamano).InclusiveBetween(1, 50).WithMessage("El tamaño de página debe estar entre 1 y 50.");
        RuleFor(c => c.Estado).IsInEnum().WithMessage("Estado desconocido.");
    }
}

internal sealed class ListarCasosManejador(ICasoRepositorio casos, IUsuarioRepositorio usuarios, IUsuarioActual usuario)
    : IManejador<ListarCasosConsulta, Paginado<CasoResumenDto>>
{
    public async Task<Paginado<CasoResumenDto>> Manejar(ListarCasosConsulta consulta, CancellationToken ct)
    {
        Guid? soloDeCliente = usuario.EsAnalista ? null : usuario.Id;
        var (elementos, total) = await casos.Listar(soloDeCliente, consulta.Estado, consulta.Pagina, consulta.Tamano, ct);
        var nombres = await usuarios.ObtenerNombres(elementos.Select(c => c.ClienteId).Distinct(), ct);
        var dtos = elementos
            .Select(c => c.AResumen(usuario, nombres.GetValueOrDefault(c.ClienteId, "Desconocido")))
            .ToList();
        return new Paginado<CasoResumenDto>(dtos, consulta.Pagina, consulta.Tamano, total);
    }
}

// ---------- Obtener ----------
public sealed record ObtenerCasoConsulta(Guid Id) : IConsulta<CasoDetalleDto>;

internal sealed class ObtenerCasoManejador(ICasoRepositorio casos, IUsuarioRepositorio usuarios, IUsuarioActual usuario)
    : IManejador<ObtenerCasoConsulta, CasoDetalleDto>
{
    public async Task<CasoDetalleDto> Manejar(ObtenerCasoConsulta consulta, CancellationToken ct)
    {
        var caso = await casos.ObtenerVisible(consulta.Id, usuario, ct);
        return caso.ADetalle(usuario, await usuarios.NombreDe(caso.ClienteId, ct));
    }
}
