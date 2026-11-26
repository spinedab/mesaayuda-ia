namespace MesaAyuda.Dominio.Usuarios;

public static class Roles
{
    public const string Cliente = "Cliente";
    public const string Analista = "Analista";
}

public sealed class Usuario
{
    private Usuario() { } // EF Core

    public Usuario(Guid id, string nombre, string email, string rol)
    {
        if (rol is not (Roles.Cliente or Roles.Analista))
            throw new ArgumentException($"Rol desconocido: {rol}", nameof(rol));
        Id = id;
        Nombre = nombre.Trim();
        Email = email.Trim().ToLowerInvariant();
        Rol = rol;
    }

    public Guid Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string Rol { get; private set; } = Roles.Cliente;
    public string HashPassword { get; private set; } = string.Empty;

    public void EstablecerHashPassword(string hash) => HashPassword = hash;
}
