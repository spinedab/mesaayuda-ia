import { ChangeDetectionStrategy, Component, computed, effect, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Respuesta } from '../../../core/modelos';
import { FuentesCitadas } from '../../../shared/fuentes-citadas';

const MOTIVOS: Record<string, string> = {
  sin_evidencia: 'El asistente no encontró esta información en los manuales. Responde manualmente.',
  sin_citas: 'La respuesta no cita ninguna fuente: verifícala contra los manuales antes de publicarla.',
  inyeccion_detectada: 'El texto del caso parece intentar manipular al asistente; no se generó respuesta.',
};

/**
 * Respuesta sugerida por la IA con sus fuentes. Solo quien puede revisar (rol Analista)
 * ve el editor y los botones para publicar o descartar.
 */
@Component({
  selector: 'app-panel-sugerencia',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, FuentesCitadas],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="sugerencia" [attr.aria-label]="'Respuesta sugerida por ' + sugerencia().autorNombre">
      <header class="sugerencia__cabecera">
        <h3>Respuesta sugerida</h3>
        <span class="insignia insignia--pendiente">Pendiente de revisión</span>
        <span class="sugerencia__meta">{{ sugerencia().autorNombre }} · {{ sugerencia().tokensUsados }} tokens</span>
      </header>

      @if (advertencia(); as texto) {
        <p class="aviso aviso--advertencia" role="status">{{ texto }}</p>
      }

      @if (puedeRevisar()) {
        <mat-form-field appearance="outline">
          <mat-label>Texto que verá el cliente</mat-label>
          <textarea matInput rows="7" maxlength="4000" [ngModel]="texto()" (ngModelChange)="texto.set($event)"></textarea>
          @if (editada()) {
            <mat-hint>Editaste la sugerencia: se publicará tu versión.</mat-hint>
          }
        </mat-form-field>
      } @else {
        <p class="sugerencia__texto">{{ sugerencia().texto }}</p>
      }

      <app-fuentes-citadas [fuentes]="sugerencia().fuentes" />

      @if (puedeRevisar()) {
        <footer class="sugerencia__acciones">
          <button mat-button type="button" class="accion-descartar" [disabled]="ocupado()" (click)="descartar.emit()">
            Descartar
          </button>
          <button
            mat-flat-button type="button" class="accion-aprobar"
            [disabled]="ocupado() || texto().trim().length === 0"
            (click)="aprobar.emit(editada() ? texto().trim() : null)"
          >
            {{ editada() ? 'Publicar versión editada' : 'Aprobar y publicar' }}
          </button>
        </footer>
      }
    </article>
  `,
})
export class PanelSugerencia {
  readonly sugerencia = input.required<Respuesta>();
  readonly puedeRevisar = input(false);
  readonly ocupado = input(false);
  /** Emite el texto editado, o null si se aprueba tal como la generó la IA. */
  readonly aprobar = output<string | null>();
  readonly descartar = output<void>();

  protected readonly texto = signal('');
  protected readonly editada = computed(() => this.texto().trim() !== this.sugerencia().texto.trim());
  protected readonly advertencia = computed(() => {
    const s = this.sugerencia();
    return s.anclada === false ? (MOTIVOS[s.motivoIa ?? ''] ?? 'Respuesta sin respaldo verificado.') : null;
  });

  constructor() {
    // Cuando llega (o cambia) la sugerencia, el editor arranca con el texto de la IA.
    effect(() => this.texto.set(this.sugerencia().texto));
  }
}
