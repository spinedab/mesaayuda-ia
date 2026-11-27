import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatPaginatorIntl, MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { AuthService } from '../../../core/auth/auth.service';
import { ESTADOS, ETIQUETA_ESTADO } from '../../../core/modelos';
import { EstadoCarga } from '../../../shared/estado-carga';
import { Insignia } from '../../../shared/insignia';
import { PaginadorEs } from '../../../shared/paginador-es';
import { CasosStore } from './casos.store';

@Component({
  selector: 'app-casos-lista-page',
  imports: [
    DatePipe, RouterLink, MatButtonModule, MatFormFieldModule, MatPaginatorModule, MatSelectModule, MatTableModule,
    EstadoCarga, Insignia,
  ],
  providers: [CasosStore, { provide: MatPaginatorIntl, useClass: PaginadorEs }],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="encabezado">
      <div>
        <h1>{{ auth.esAnalista() ? 'Todos los casos' : 'Mis casos' }}</h1>
        <p>{{ store.total() }} {{ store.total() === 1 ? 'caso' : 'casos' }}</p>
      </div>
      <div class="encabezado__acciones">
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Estado</mat-label>
          <mat-select [value]="store.estado()" (valueChange)="store.filtrarPorEstado($event)">
            <mat-option [value]="null">Todos</mat-option>
            @for (estado of estados; track estado) {
              <mat-option [value]="estado">{{ etiquetas[estado] }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        @if (!auth.esAnalista()) {
          <a mat-flat-button routerLink="/casos/nuevo">Nuevo caso</a>
        }
      </div>
    </header>

    <app-estado-carga [cargando]="store.cargando()" [error]="store.error()" (reintentar)="store.cargar()">
      @if (store.vacio()) {
        <p class="aviso">
          @if (store.estado()) {
            No hay casos en este estado.
          } @else if (auth.esAnalista()) {
            Todavía no hay casos registrados.
          } @else {
            Aún no has registrado casos. Usa “Nuevo caso” para crear el primero.
          }
        </p>
      } @else {
        <table mat-table [dataSource]="store.casos()" class="tabla-casos">
          <caption class="solo-lectores">Listado de casos de soporte</caption>

          <ng-container matColumnDef="titulo">
            <th mat-header-cell *matHeaderCellDef scope="col">Caso</th>
            <td mat-cell *matCellDef="let caso">
              <a [routerLink]="['/casos', caso.id]">{{ caso.titulo }}</a>
              @if (caso.sugerenciasPendientes > 0) {
                <span class="insignia insignia--pendiente">IA por revisar</span>
              }
            </td>
          </ng-container>

          <ng-container matColumnDef="cliente">
            <th mat-header-cell *matHeaderCellDef scope="col">Cliente</th>
            <td mat-cell *matCellDef="let caso">{{ caso.clienteNombre }}</td>
          </ng-container>

          <ng-container matColumnDef="prioridad">
            <th mat-header-cell *matHeaderCellDef scope="col">Prioridad</th>
            <td mat-cell *matCellDef="let caso"><app-insignia [prioridad]="caso.prioridad" /></td>
          </ng-container>

          <ng-container matColumnDef="estado">
            <th mat-header-cell *matHeaderCellDef scope="col">Estado</th>
            <td mat-cell *matCellDef="let caso"><app-insignia [estado]="caso.estado" /></td>
          </ng-container>

          <ng-container matColumnDef="respuestas">
            <th mat-header-cell *matHeaderCellDef scope="col">Respuestas</th>
            <td mat-cell *matCellDef="let caso">{{ caso.respuestas }}</td>
          </ng-container>

          <ng-container matColumnDef="fecha">
            <th mat-header-cell *matHeaderCellDef scope="col">Creado</th>
            <td mat-cell *matCellDef="let caso">{{ caso.fechaCreacion | date: 'dd/MM/yyyy HH:mm' }}</td>
          </ng-container>

          <tr mat-header-row *matHeaderRowDef="columnas()"></tr>
          <tr mat-row *matRowDef="let fila; columns: columnas()"></tr>
        </table>
      }

      <mat-paginator
        [length]="store.total()"
        [pageIndex]="store.pagina() - 1"
        [pageSize]="store.tamano()"
        [pageSizeOptions]="[5, 10, 20]"
        (page)="paginar($event)"
        aria-label="Paginación de casos"
        showFirstLastButtons
      />
    </app-estado-carga>
  `,
})
export class CasosListaPage implements OnInit {
  protected readonly store = inject(CasosStore);
  protected readonly auth = inject(AuthService);
  protected readonly estados = ESTADOS;
  protected readonly etiquetas = ETIQUETA_ESTADO;

  /** El cliente no necesita ver su propio nombre en cada fila. */
  protected columnas(): string[] {
    const base = ['titulo', 'prioridad', 'estado', 'respuestas', 'fecha'];
    return this.auth.esAnalista() ? ['titulo', 'cliente', ...base.slice(1)] : base;
  }

  ngOnInit(): void {
    this.store.cargar();
  }

  protected paginar(evento: PageEvent): void {
    this.store.irAPagina(evento.pageIndex + 1, evento.pageSize);
  }
}
