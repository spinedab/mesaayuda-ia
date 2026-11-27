import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnDestroy, effect, inject, input, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from '../../../core/auth/auth.service';
import { ETIQUETA_ESTADO } from '../../../core/modelos';
import { EstadoCarga } from '../../../shared/estado-carga';
import { FuentesCitadas } from '../../../shared/fuentes-citadas';
import { Insignia } from '../../../shared/insignia';
import { CasoDetalleStore } from './caso-detalle.store';
import { PanelSugerencia } from './panel-sugerencia';

@Component({
  selector: 'app-caso-detalle-page',
  imports: [
    DatePipe, ReactiveFormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule,
    MatProgressBarModule, EstadoCarga, FuentesCitadas, Insignia, PanelSugerencia,
  ],
  providers: [CasoDetalleStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a mat-button routerLink="/casos" class="volver">← Volver a casos</a>

    <app-estado-carga [cargando]="store.cargando()" [error]="store.error()" (reintentar)="store.cargar(id())">
      @if (store.caso(); as caso) {
        <header class="encabezado">
          <div>
            <h1>{{ caso.titulo }}</h1>
            <p>
              <app-insignia [estado]="caso.estado" />
              <app-insignia [prioridad]="caso.prioridad" />
              {{ caso.clienteNombre }} · {{ caso.fechaCreacion | date: 'dd/MM/yyyy HH:mm' }}
            </p>
          </div>
          @if (auth.esAnalista() && store.siguiente(); as siguiente) {
            <button mat-stroked-button type="button" [disabled]="store.ocupado()" (click)="store.avanzarEstado()">
              Pasar a {{ etiquetas[siguiente] }}
            </button>
          }
        </header>

        <section aria-labelledby="titulo-descripcion">
          <h2 id="titulo-descripcion">Descripción</h2>
          <p class="descripcion">{{ caso.descripcion }}</p>
        </section>

        @if (store.errorAccion(); as mensaje) {
          <p class="aviso aviso--error" role="alert">{{ mensaje }}</p>
        }

        <section aria-labelledby="titulo-historial">
          <h2 id="titulo-historial">Historial de respuestas</h2>
          @for (respuesta of store.historial(); track respuesta.id) {
            <article class="respuesta" [class.respuesta--descartada]="respuesta.estado === 'Descartada'">
              <header>
                <strong>{{ respuesta.autorNombre }}</strong>
                @if (respuesta.tipoAutor === 'IA') {
                  <span class="insignia insignia--ia">
                    IA{{ respuesta.editadaPorAnalista ? ' · editada por analista' : ' · aprobada por analista' }}
                  </span>
                }
                @if (respuesta.estado === 'Descartada') {
                  <span class="insignia insignia--neutra">Descartada (no visible para el cliente)</span>
                }
                <time [attr.datetime]="respuesta.fecha">{{ respuesta.fecha | date: 'dd/MM/yyyy HH:mm' }}</time>
              </header>
              <p class="respuesta__texto">{{ respuesta.texto }}</p>
              @if (respuesta.tipoAutor === 'IA' && respuesta.fuentes.length > 0) {
                <app-fuentes-citadas [fuentes]="respuesta.fuentes" />
              }
            </article>
          } @empty {
            <p class="aviso">Este caso aún no tiene respuestas.</p>
          }
        </section>

        @if (auth.esAnalista() && !store.cerrado()) {
          <section aria-labelledby="titulo-asistente" class="asistente">
            <div class="asistente__cabecera">
              <h2 id="titulo-asistente">Asistente de IA</h2>
              @if (store.generando()) {
                <button mat-button type="button" (click)="store.cancelarSugerencia()">Cancelar</button>
              } @else {
                <button mat-flat-button type="button" class="accion-sugerir" (click)="store.pedirSugerencia()">
                  Pedir sugerencia a la IA
                </button>
              }
            </div>

            @if (store.generacion(); as generacion) {
              <article class="sugerencia sugerencia--generando" aria-live="polite" aria-busy="true">
                <mat-progress-bar mode="indeterminate" aria-label="Generando sugerencia" />
                @if (generacion.texto) {
                  <p class="sugerencia__texto">{{ generacion.texto }}</p>
                } @else {
                  <p class="sugerencia__texto">Buscando en los manuales…</p>
                }
                @if (generacion.fuentes.length > 0) {
                  <app-fuentes-citadas [fuentes]="generacion.fuentes" [enCurso]="true" />
                }
              </article>
            }

            @for (sugerencia of store.sugerenciasPendientes(); track sugerencia.id) {
              <app-panel-sugerencia
                [sugerencia]="sugerencia"
                [puedeRevisar]="auth.esAnalista()"
                [ocupado]="store.ocupado()"
                (aprobar)="store.aprobar(sugerencia.id, $event)"
                (descartar)="store.descartar(sugerencia.id)"
              />
            }
          </section>
        }

        @if (!store.cerrado()) {
          <section aria-labelledby="titulo-responder">
            <h2 id="titulo-responder">{{ auth.esAnalista() ? 'Responder manualmente' : 'Agregar un comentario' }}</h2>
            <form class="formulario" [formGroup]="formulario" (ngSubmit)="responder()" novalidate>
              <mat-form-field appearance="outline">
                <mat-label>Mensaje</mat-label>
                <textarea matInput rows="4" maxlength="4000" formControlName="texto"></textarea>
                @if (formulario.controls.texto.hasError('required')) {
                  <mat-error>Escribe un mensaje antes de enviar.</mat-error>
                }
              </mat-form-field>
              <div class="formulario__acciones">
                <button mat-stroked-button type="submit" [disabled]="store.ocupado()">Enviar</button>
              </div>
            </form>
          </section>
        } @else {
          <p class="aviso">El caso está cerrado y ya no admite respuestas.</p>
        }
      }
    </app-estado-carga>
  `,
})
export class CasoDetallePage implements OnDestroy {
  /** Parámetro `:id` de la ruta (withComponentInputBinding). */
  readonly id = input.required<string>();

  protected readonly store = inject(CasoDetalleStore);
  protected readonly auth = inject(AuthService);
  protected readonly etiquetas = ETIQUETA_ESTADO;

  protected readonly formulario = inject(FormBuilder).nonNullable.group({
    texto: ['', [Validators.required, Validators.maxLength(4000)]],
  });

  constructor() {
    effect(() => {
      const id = this.id();
      // untracked: la carga lee otras señales (p. ej. el token en el interceptor) y no deben
      // convertirse en dependencias; si no, al cerrar sesión se relanzaría la petición sin token.
      untracked(() => this.store.cargar(id));
    });
  }

  protected responder(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }
    this.store.responder(this.formulario.getRawValue().texto.trim(), () => this.formulario.reset());
  }

  ngOnDestroy(): void {
    this.store.cancelarSugerencia(); // al salir de la pantalla se aborta la generación en curso
  }
}
