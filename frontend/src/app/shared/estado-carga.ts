import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';

/** Envoltorio reutilizable para los tres estados de una vista remota: cargando, error y contenido. */
@Component({
  selector: 'app-estado-carga',
  imports: [MatButtonModule, MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (cargando()) {
      <mat-progress-bar mode="indeterminate" aria-label="Cargando" />
    }
    @if (error(); as mensaje) {
      <div class="aviso aviso--error" role="alert">
        <span>{{ mensaje }}</span>
        <button mat-button type="button" (click)="reintentar.emit()">Reintentar</button>
      </div>
    } @else {
      <ng-content />
    }
  `,
})
export class EstadoCarga {
  readonly cargando = input(false);
  readonly error = input<string | null>(null);
  readonly reintentar = output<void>();
}
