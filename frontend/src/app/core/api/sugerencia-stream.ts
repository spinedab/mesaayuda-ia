import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { FuenteCitada, Respuesta } from '../modelos';
import { API_URL } from './api-url';

export type EventoSugerencia =
  | { tipo: 'fuentes'; fuentes: FuenteCitada[] }
  | { tipo: 'token'; texto: string }
  | { tipo: 'guardada'; respuesta: Respuesta };

/**
 * Lee la sugerencia en Server-Sent Events. Se usa `fetch` en vez de `EventSource`
 * porque el endpoint es POST y necesita la cabecera Authorization.
 * Cancelar la suscripción aborta la petición (y deja de consumir tokens del LLM).
 */
@Injectable({ providedIn: 'root' })
export class SugerenciaStream {
  private readonly auth = inject(AuthService);
  private readonly api = inject(API_URL);

  pedir(casoId: string): Observable<EventoSugerencia> {
    return new Observable<EventoSugerencia>((observador) => {
      const control = new AbortController();

      const leer = async (): Promise<void> => {
        const respuesta = await fetch(`${this.api}/casos/${casoId}/sugerencia/stream`, {
          method: 'POST',
          headers: { Authorization: `Bearer ${this.auth.token() ?? ''}`, Accept: 'text/event-stream' },
          signal: control.signal,
        });
        if (!respuesta.ok || !respuesta.body) {
          const cuerpo: unknown = await respuesta.json().catch(() => null);
          throw new HttpErrorResponse({ status: respuesta.status, error: cuerpo });
        }

        const lector = respuesta.body.pipeThrough(new TextDecoderStream()).getReader();
        let pendiente = '';
        for (;;) {
          const { value, done } = await lector.read();
          if (done) {
            break;
          }
          pendiente += value;
          const bloques = pendiente.split('\n\n');
          pendiente = bloques.pop() ?? '';
          for (const bloque of bloques) {
            const evento = interpretar(bloque);
            if (evento) {
              observador.next(evento);
            }
          }
        }
        observador.complete();
      };

      leer().catch((error: unknown) => {
        if (!control.signal.aborted) {
          observador.error(error);
        }
      });
      return () => control.abort();
    });
  }
}

/** Convierte un bloque SSE (`event: x` + `data: {...}`) en un evento tipado. */
export function interpretar(bloque: string): EventoSugerencia | null {
  let nombre = '';
  let datos = '';
  for (const linea of bloque.split('\n')) {
    if (linea.startsWith('event:')) {
      nombre = linea.slice(6).trim();
    } else if (linea.startsWith('data:')) {
      datos += linea.slice(5).trim();
    }
  }
  if (!nombre || !datos) {
    return null;
  }
  const json: unknown = JSON.parse(datos);
  switch (nombre) {
    case 'fuentes':
      return { tipo: 'fuentes', fuentes: json as FuenteCitada[] };
    case 'token':
      return { tipo: 'token', texto: (json as { texto: string }).texto };
    case 'guardada':
      return { tipo: 'guardada', respuesta: json as Respuesta };
    case 'error':
      throw new HttpErrorResponse({ status: 503, error: { detail: (json as { detalle: string }).detalle } });
    default:
      return null;
  }
}
