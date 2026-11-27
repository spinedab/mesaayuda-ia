import { CasoResumen, Paginado, Respuesta, Sesion } from '../core/modelos';

/** Datos de prueba compartidos por los specs. */
export function sesionDe(rol: 'Cliente' | 'Analista', minutos = 60): Sesion {
  return {
    token: `token-${rol}`,
    expira: new Date(Date.now() + minutos * 60_000).toISOString(),
    usuario: { id: 'u1', nombre: rol === 'Analista' ? 'Ana Analista' : 'Carlos Cliente', email: 'x@mesaayuda.test', rol },
  };
}

export function casoResumen(parcial: Partial<CasoResumen> = {}): CasoResumen {
  return {
    id: 'c1', titulo: 'No puedo anular una factura', prioridad: 'Alta', estado: 'Abierto',
    fechaCreacion: '2026-01-15T10:00:00Z', clienteId: 'u1', clienteNombre: 'Carlos Cliente',
    respuestas: 0, sugerenciasPendientes: 0, ...parcial,
  };
}

export function pagina(elementos: CasoResumen[], total = elementos.length): Paginado<CasoResumen> {
  return { elementos, pagina: 1, tamano: 10, total, totalPaginas: Math.ceil(total / 10) };
}

export function sugerencia(parcial: Partial<Respuesta> = {}): Respuesta {
  return {
    id: 'r1', texto: 'Emite una nota de crédito desde la factura [1].', tipoAutor: 'IA',
    autorNombre: 'Asistente IA (mock)', estado: 'Sugerida', fecha: '2026-01-15T10:05:00Z',
    fuentes: [{
      documento: '03-notas-de-credito-y-reembolsos.md', seccion: 'Notas de crédito', pagina: null,
      fragmento: 'Emitir una nota de crédito es el único método legal…', puntaje: 0.71, citada: true,
    }],
    anclada: true, motivoIa: null, tokensUsados: 1200, editadaPorAnalista: false, fechaPublicacion: null,
    ...parcial,
  };
}
