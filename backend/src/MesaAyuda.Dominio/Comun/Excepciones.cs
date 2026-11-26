namespace MesaAyuda.Dominio.Comun;

/// <summary>Se violó una regla de negocio del dominio (se traduce a HTTP 409).</summary>
public sealed class ReglaDeNegocioException(string codigo, string mensaje) : Exception(mensaje)
{
    public string Codigo { get; } = codigo;
}
