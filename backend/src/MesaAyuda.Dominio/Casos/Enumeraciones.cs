namespace MesaAyuda.Dominio.Casos;

public enum Prioridad { Baja = 1, Media = 2, Alta = 3, Critica = 4 }

/// <summary>Flujo lineal: Abierto → EnProceso → Resuelto → Cerrado.</summary>
public enum EstadoCaso { Abierto = 1, EnProceso = 2, Resuelto = 3, Cerrado = 4 }

public enum TipoAutor { Humano = 1, IA = 2 }

/// <summary>
/// Una respuesta de IA nace como <see cref="Sugerida"/> y solo llega al cliente
/// cuando un analista la aprueba (<see cref="Publicada"/>).
/// </summary>
public enum EstadoRespuesta { Sugerida = 1, Publicada = 2, Descartada = 3 }
