using FluentValidation;
using MesaAyuda.Aplicacion.Abstracciones;
using MesaAyuda.Aplicacion.Comun;

namespace MesaAyuda.Aplicacion.Autenticacion;

public sealed record UsuarioDto(Guid Id, string Nombre, string Email, string Rol);

public sealed record SesionDto(string Token, DateTime Expira, UsuarioDto Usuario);

public sealed record IniciarSesionComando(string Email, string Password) : IComando<SesionDto>;

internal sealed class IniciarSesionValidador : AbstractValidator<IniciarSesionComando>
{
    public IniciarSesionValidador()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().WithMessage("Ingresa un correo válido.");
        RuleFor(c => c.Password).NotEmpty().WithMessage("La contraseña es obligatoria.");
    }
}

internal sealed class IniciarSesionManejador(
    IUsuarioRepositorio usuarios, IHasherPassword hasher, IGeneradorToken tokens)
    : IManejador<IniciarSesionComando, SesionDto>
{
    public async Task<SesionDto> Manejar(IniciarSesionComando comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorEmail(comando.Email.Trim().ToLowerInvariant(), ct);
        // Mismo error para "no existe" y "contraseña incorrecta": no revela qué correos están registrados.
        if (usuario is null || !hasher.Verificar(usuario, comando.Password))
            throw new CredencialesInvalidasException();

        var token = tokens.Generar(usuario);
        return new SesionDto(token.Token, token.Expira,
            new UsuarioDto(usuario.Id, usuario.Nombre, usuario.Email, usuario.Rol));
    }
}
