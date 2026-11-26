using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Autenticacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesaAyuda.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AutenticacionController(IDespachador despachador) : ControllerBase
{
    /// <summary>Inicia sesión y devuelve un JWT con el rol del usuario.</summary>
    /// <remarks>Usuarios de demostración: ver README (rol Cliente y rol Analista).</remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<SesionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<SesionDto> IniciarSesion(IniciarSesionComando comando, CancellationToken ct) =>
        await despachador.Enviar(comando, ct);
}
