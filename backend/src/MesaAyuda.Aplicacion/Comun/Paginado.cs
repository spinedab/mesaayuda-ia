namespace MesaAyuda.Aplicacion.Comun;

public sealed record Paginado<T>(IReadOnlyList<T> Elementos, int Pagina, int Tamano, int Total)
{
    public int TotalPaginas => Tamano == 0 ? 0 : (int)Math.Ceiling(Total / (double)Tamano);
}
