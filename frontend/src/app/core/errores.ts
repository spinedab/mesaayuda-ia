import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './modelos';

const POR_ESTADO: Record<number, string> = {
  0: 'No pudimos conectar con el servidor. Revisa tu conexión e inténtalo de nuevo.',
  401: 'Tu sesión expiró. Inicia sesión de nuevo.',
  403: 'No tienes permiso para realizar esta acción.',
  404: 'No encontramos lo que buscas. Puede que ya no exista.',
  429: 'Hiciste demasiadas solicitudes seguidas. Espera un momento.',
  503: 'El asistente de IA no está disponible en este momento. Puedes responder manualmente.',
};

/**
 * Convierte cualquier error en un mensaje que una persona pueda entender.
 * Prioriza el `detail` del ProblemDetails de la API (ya viene redactado para el usuario).
 */
export function mensajeDeError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problema = (typeof error.error === 'object' ? error.error : null) as ProblemDetails | null;
    const deCampos = problema?.errors ? Object.values(problema.errors).flat().join(' ') : '';
    if (error.status >= 500 && error.status !== 503) {
      return 'Algo falló de nuestro lado. Inténtalo de nuevo en unos minutos.';
    }
    return deCampos || problema?.detail || POR_ESTADO[error.status] || 'Ocurrió un error inesperado.';
  }
  if (error instanceof Error && error.message) {
    return error.message;
  }
  return 'Ocurrió un error inesperado.';
}
