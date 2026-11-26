using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Dominio.Usuarios;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MesaAyuda.Infraestructura.Seguridad;

public sealed class OpcionesJwt
{
    public const string Seccion = "Jwt";

    /// <summary>Clave simétrica (≥ 32 caracteres). Llega por variable de entorno o user-secrets, nunca del repositorio.</summary>
    public string Clave { get; set; } = string.Empty;
    public string Emisor { get; set; } = "mesaayuda-api";
    public string Audiencia { get; set; } = "mesaayuda-portal";
    public int MinutosExpiracion { get; set; } = 120;

    public SymmetricSecurityKey ClaveDeFirma() => new(Encoding.UTF8.GetBytes(Clave));
}

internal sealed class GeneradorJwt(IOptions<OpcionesJwt> opciones, TimeProvider reloj) : IGeneradorToken
{
    public TokenEmitido Generar(Usuario usuario)
    {
        var o = opciones.Value;
        var expira = reloj.GetUtcNow().UtcDateTime.AddMinutes(o.MinutosExpiracion);
        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, usuario.Email),
            new(JwtRegisteredClaimNames.Name, usuario.Nombre),
            new("role", usuario.Rol),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        ];
        var token = new JwtSecurityToken(o.Emisor, o.Audiencia, claims, expires: expira,
            signingCredentials: new SigningCredentials(o.ClaveDeFirma(), SecurityAlgorithms.HmacSha256));
        return new TokenEmitido(new JwtSecurityTokenHandler().WriteToken(token), expira);
    }
}

/// <summary>Adaptador sobre el hasher de ASP.NET Identity (PBKDF2 con sal por usuario).</summary>
internal sealed class HasherPassword : IHasherPassword
{
    private readonly PasswordHasher<Usuario> _hasher = new();

    public string Hashear(Usuario usuario, string password) => _hasher.HashPassword(usuario, password);

    public bool Verificar(Usuario usuario, string password) =>
        _hasher.VerifyHashedPassword(usuario, usuario.HashPassword, password) != PasswordVerificationResult.Failed;
}
