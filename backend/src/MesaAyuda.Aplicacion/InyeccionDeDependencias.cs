using FluentValidation;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Casos;
using MesaAyuda.Aplicacion.Comun;
using Microsoft.Extensions.DependencyInjection;

namespace MesaAyuda.Aplicacion;

public static class InyeccionDeDependencias
{
    public static IServiceCollection AgregarAplicacion(this IServiceCollection servicios)
    {
        var ensamblado = typeof(InyeccionDeDependencias).Assembly;

        servicios.AddScoped<IDespachador, Despachador>();
        servicios.AddScoped<SugerenciaEnStreaming>();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddValidatorsFromAssembly(ensamblado, includeInternalTypes: true);

        // El orden importa: logging envuelve a validación, que envuelve al manejador.
        servicios.AddScoped(typeof(IComportamiento<,>), typeof(ComportamientoLogging<,>));
        servicios.AddScoped(typeof(IComportamiento<,>), typeof(ComportamientoValidacion<,>));

        var manejadores =
            from tipo in ensamblado.GetTypes()
            where tipo is { IsAbstract: false, IsInterface: false }
            from contrato in tipo.GetInterfaces()
            where contrato.IsGenericType && contrato.GetGenericTypeDefinition() == typeof(IManejador<,>)
            select (contrato, tipo);
        foreach (var (contrato, tipo) in manejadores)
            servicios.AddScoped(contrato, tipo);

        return servicios;
    }
}
