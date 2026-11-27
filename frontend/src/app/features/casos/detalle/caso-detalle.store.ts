import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { CasosApi } from '../../../core/api/casos.api';
import { SugerenciaStream } from '../../../core/api/sugerencia-stream';
import { mensajeDeError } from '../../../core/errores';
import { CasoDetalle, EstadoCaso, FuenteCitada, Respuesta, siguienteEstado } from '../../../core/modelos';

/** Borrador que se va llenando mientras el LLM genera (streaming). */
export interface Generacion {
  texto: string;
  fuentes: FuenteCitada[];
}

/** Estado de la pantalla de detalle con Signals: el caso, la acción en curso y la sugerencia en streaming. */
@Injectable()
export class CasoDetalleStore {
  private readonly api = inject(CasosApi);
  private readonly stream = inject(SugerenciaStream);
  private suscripcionStream: Subscription | null = null;

  readonly caso = signal<CasoDetalle | null>(null);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  /** Error de una acción (aprobar, responder…): no reemplaza la vista, se muestra junto al contenido. */
  readonly errorAccion = signal<string | null>(null);
  readonly ocupado = signal(false);
  readonly generacion = signal<Generacion | null>(null);

  readonly generando = computed(() => this.generacion() !== null);
  readonly sugerenciasPendientes = computed(() => this.respuestas('Sugerida'));
  readonly historial = computed(() => (this.caso()?.respuestas ?? []).filter((r) => r.estado !== 'Sugerida'));
  readonly siguiente = computed<EstadoCaso | null>(() => {
    const caso = this.caso();
    return caso ? siguienteEstado(caso.estado) : null;
  });
  readonly cerrado = computed(() => this.caso()?.estado === 'Cerrado');

  cargar(id: string): void {
    this.cargando.set(true);
    this.error.set(null);
    this.api.obtener(id).subscribe({
      next: (caso) => {
        this.caso.set(caso);
        this.cargando.set(false);
      },
      error: (e: unknown) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  /** Pide la sugerencia en streaming: primero llegan las fuentes, luego el texto token a token. */
  pedirSugerencia(): void {
    const caso = this.caso();
    if (!caso || this.generando()) {
      return;
    }
    this.errorAccion.set(null);
    this.generacion.set({ texto: '', fuentes: [] });
    this.suscripcionStream = this.stream.pedir(caso.id).subscribe({
      next: (evento) => {
        switch (evento.tipo) {
          case 'fuentes':
            this.generacion.update((g) => g && { ...g, fuentes: evento.fuentes });
            break;
          case 'token':
            this.generacion.update((g) => g && { ...g, texto: g.texto + evento.texto });
            break;
          case 'guardada':
            // La respuesta guardada es la canónica (el servicio pudo corregirla tras validar la salida).
            this.agregarOReemplazar(evento.respuesta);
            this.generacion.set(null);
            break;
        }
      },
      error: (e: unknown) => {
        this.generacion.set(null);
        this.errorAccion.set(mensajeDeError(e));
      },
      complete: () => this.generacion.set(null),
    });
  }

  cancelarSugerencia(): void {
    this.suscripcionStream?.unsubscribe();
    this.generacion.set(null);
  }

  aprobar(respuestaId: string, textoEditado: string | null): void {
    this.conCaso((id) => this.api.aprobar(id, respuestaId, textoEditado), (r) => this.agregarOReemplazar(r));
  }

  descartar(respuestaId: string): void {
    this.conCaso((id) => this.api.descartar(id, respuestaId), (r) => this.agregarOReemplazar(r));
  }

  responder(texto: string, alTerminar?: () => void): void {
    this.conCaso(
      (id) => this.api.responder(id, texto),
      (r) => {
        this.agregarOReemplazar(r);
        alTerminar?.();
      },
    );
  }

  avanzarEstado(): void {
    const siguiente = this.siguiente();
    if (siguiente) {
      this.conCaso((id) => this.api.cambiarEstado(id, siguiente), (caso) => this.caso.set(caso));
    }
  }

  private conCaso<T>(accion: (id: string) => Observable<T>, exito: (valor: T) => void): void {
    const caso = this.caso();
    if (!caso || this.ocupado()) {
      return;
    }
    this.ocupado.set(true);
    this.errorAccion.set(null);
    accion(caso.id).subscribe({
      next: (valor) => {
        exito(valor);
        this.ocupado.set(false);
      },
      error: (e: unknown) => {
        this.errorAccion.set(mensajeDeError(e));
        this.ocupado.set(false);
      },
    });
  }

  private respuestas(estado: Respuesta['estado']): Respuesta[] {
    return (this.caso()?.respuestas ?? []).filter((r) => r.estado === estado);
  }

  private agregarOReemplazar(respuesta: Respuesta): void {
    this.caso.update((caso) => {
      if (!caso) {
        return caso;
      }
      const existe = caso.respuestas.some((r) => r.id === respuesta.id);
      const respuestas = existe
        ? caso.respuestas.map((r) => (r.id === respuesta.id ? respuesta : r))
        : [...caso.respuestas, respuesta];
      return { ...caso, respuestas };
    });
  }
}
