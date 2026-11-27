// Contratos de la API .NET (los enums viajan como texto).

export type Rol = 'Cliente' | 'Analista';
export type EstadoCaso = 'Abierto' | 'EnProceso' | 'Resuelto' | 'Cerrado';
export type Prioridad = 'Baja' | 'Media' | 'Alta' | 'Critica';
export type TipoAutor = 'Humano' | 'IA';
export type EstadoRespuesta = 'Sugerida' | 'Publicada' | 'Descartada';

export const ESTADOS: readonly EstadoCaso[] = ['Abierto', 'EnProceso', 'Resuelto', 'Cerrado'];
export const PRIORIDADES: readonly Prioridad[] = ['Baja', 'Media', 'Alta', 'Critica'];

export const ETIQUETA_ESTADO: Record<EstadoCaso, string> = {
  Abierto: 'Abierto',
  EnProceso: 'En proceso',
  Resuelto: 'Resuelto',
  Cerrado: 'Cerrado',
};

export const ETIQUETA_PRIORIDAD: Record<Prioridad, string> = {
  Baja: 'Baja',
  Media: 'Media',
  Alta: 'Alta',
  Critica: 'Crítica',
};

/** Siguiente paso del flujo lineal, o null si el caso ya está cerrado. */
export function siguienteEstado(estado: EstadoCaso): EstadoCaso | null {
  return ESTADOS[ESTADOS.indexOf(estado) + 1] ?? null;
}

export interface Usuario {
  id: string;
  nombre: string;
  email: string;
  rol: Rol;
}

export interface Sesion {
  token: string;
  expira: string;
  usuario: Usuario;
}

export interface FuenteCitada {
  documento: string;
  seccion: string;
  pagina: number | null;
  fragmento: string;
  puntaje: number;
  citada: boolean;
}

export interface Respuesta {
  id: string;
  texto: string;
  tipoAutor: TipoAutor;
  autorNombre: string;
  estado: EstadoRespuesta;
  fuentes: FuenteCitada[];
  fecha: string;
  anclada: boolean | null;
  motivoIa: string | null;
  tokensUsados: number;
  editadaPorAnalista: boolean;
  fechaPublicacion: string | null;
}

export interface CasoResumen {
  id: string;
  titulo: string;
  prioridad: Prioridad;
  estado: EstadoCaso;
  fechaCreacion: string;
  clienteId: string;
  clienteNombre: string;
  respuestas: number;
  sugerenciasPendientes: number;
}

export interface CasoDetalle {
  id: string;
  titulo: string;
  descripcion: string;
  prioridad: Prioridad;
  estado: EstadoCaso;
  fechaCreacion: string;
  clienteId: string;
  clienteNombre: string;
  respuestas: Respuesta[];
}

export interface Paginado<T> {
  elementos: T[];
  pagina: number;
  tamano: number;
  total: number;
  totalPaginas: number;
}

export interface NuevoCaso {
  titulo: string;
  descripcion: string;
  prioridad: Prioridad;
}

/** RFC 9457: formato de error de la API. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  codigo?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}
