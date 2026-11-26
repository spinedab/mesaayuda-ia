namespace MesaAyuda.Dominio.Casos;

/// <summary>Objeto de valor: fragmento de un manual que respalda una respuesta de IA.</summary>
public sealed record FuenteCitada(
    string Documento,
    string Seccion,
    int? Pagina,
    string Fragmento,
    double Puntaje,
    bool Citada);
