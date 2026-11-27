import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { FuenteCitada } from '../core/modelos';

/** Lista de fuentes que respaldan una respuesta de IA. Cada fragmento se despliega con teclado (details/summary). */
@Component({
  selector: 'app-fuentes-citadas',
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (fuentes().length > 0) {
      <section class="fuentes" aria-label="Fuentes citadas">
        <h4>{{ enCurso() ? 'Fuentes consultadas' : 'Fuentes citadas' }}</h4>
        <ol>
          @for (fuente of fuentes(); track $index) {
            <li [class.fuente--no-citada]="!enCurso() && !fuente.citada">
              <details>
                <summary>
                  <strong>[{{ $index + 1 }}] {{ fuente.documento }}</strong>
                  <span class="fuente__seccion">{{ ubicacion(fuente) }}</span>
                  <span class="fuente__puntaje" title="Similitud con la pregunta">
                    {{ fuente.puntaje | number: '1.2-2' }}
                  </span>
                  @if (!enCurso() && !fuente.citada) {
                    <span class="fuente__nota">recuperada, no citada</span>
                  }
                </summary>
                <blockquote>{{ fuente.fragmento }}</blockquote>
              </details>
            </li>
          }
        </ol>
      </section>
    } @else {
      <p class="fuentes fuentes--vacias">Sin fuentes: el asistente no encontró evidencia en los manuales.</p>
    }
  `,
})
export class FuentesCitadas {
  readonly fuentes = input.required<FuenteCitada[]>();
  /** Mientras el LLM genera aún no se sabe cuáles fuentes citará. */
  readonly enCurso = input(false);

  protected ubicacion(fuente: FuenteCitada): string {
    return fuente.pagina ? `${fuente.seccion}, pág. ${fuente.pagina}` : fuente.seccion;
  }
}
