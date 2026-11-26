using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Usuarios;

namespace MesaAyuda.Api.Infraestructura;

/// <summary>Lee la identidad del JWT de la petición en curso.</summary>
internal sealed class UsuarioActual(IHttpContextAccessor acceso) : IUsuarioActual
{
    private System.Security.Claims.ClaimsPrincipal? Principal => acceso.HttpContext?.User;

    public Guid Id => Guid.TryParse(Principal?.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
    public string Nombre => Principal?.FindFirst("name")?.Value ?? "Anónimo";
    public string Rol => Principal?.FindFirst("role")?.Value ?? "Anónimo";
    public bool EsAnalista => Rol == Roles.Analista;
}
