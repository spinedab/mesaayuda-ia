import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ETIQUETA_ESTADO, ETIQUETA_PRIORIDAD, EstadoCaso, Prioridad } from '../core/modelos';

/** Etiqueta de estado o prioridad. El significado va en el texto, no solo en el color. */
@Component({
  selector: 'app-insignia',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="insignia" [class]="'insignia insignia--' + clase()">{{ etiqueta() }}</span>`,
})
export class Insignia {
  readonly estado = input<EstadoCaso | null>(null);
  readonly prioridad = input<Prioridad | null>(null);

  protected readonly etiqueta = computed(() => {
    const estado = this.estado();
    const prioridad = this.prioridad();
    return estado ? ETIQUETA_ESTADO[estado] : prioridad ? ETIQUETA_PRIORIDAD[prioridad] : '';
  });

  protected readonly clase = computed(() => (this.estado() ?? this.prioridad() ?? 'neutra').toLowerCase());
}
