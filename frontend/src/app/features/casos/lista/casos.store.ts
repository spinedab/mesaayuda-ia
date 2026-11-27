import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, catchError, of, switchMap, tap } from 'rxjs';
import { CasosApi } from '../../../core/api/casos.api';
import { mensajeDeError } from '../../../core/errores';
import { CasoResumen, EstadoCaso, Paginado } from '../../../core/modelos';

/**
 * Estado del listado con Signals. Se provee en el componente (no en root): nace y muere con la pantalla.
 * Las recargas pasan por un Subject + switchMap para que una respuesta lenta nunca pise a una más reciente.
 */
@Injectable()
export class CasosStore {
  private readonly api = inject(CasosApi);
  private readonly recargas = new Subject<void>();

  readonly pagina = signal(1);
  readonly tamano = signal(10);
  readonly estado = signal<EstadoCaso | null>(null);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  private readonly datos = signal<Paginado<CasoResumen> | null>(null);

  readonly casos = computed(() => this.datos()?.elementos ?? []);
  readonly total = computed(() => this.datos()?.total ?? 0);
  readonly vacio = computed(() => !this.cargando() && !this.error() && this.datos() !== null && this.total() === 0);

  constructor() {
    this.recargas
      .pipe(
        tap(() => {
          this.cargando.set(true);
          this.error.set(null);
        }),
        switchMap(() =>
          this.api.listar(this.pagina(), this.tamano(), this.estado()).pipe(
            catchError((e: unknown) => {
              this.error.set(mensajeDeError(e));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((pagina) => {
        if (pagina) {
          this.datos.set(pagina);
        }
        this.cargando.set(false);
      });
  }

  cargar(): void {
    this.recargas.next();
  }

  filtrarPorEstado(estado: EstadoCaso | null): void {
    this.estado.set(estado);
    this.pagina.set(1); // un filtro nuevo siempre empieza en la primera página
    this.cargar();
  }

  irAPagina(pagina: number, tamano: number): void {
    this.pagina.set(pagina);
    this.tamano.set(tamano);
    this.cargar();
  }
}
