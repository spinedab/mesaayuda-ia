import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { CasosApi } from '../../../core/api/casos.api';
import { mensajeDeError } from '../../../core/errores';
import { ETIQUETA_PRIORIDAD, PRIORIDADES, Prioridad } from '../../../core/modelos';

@Component({
  selector: 'app-caso-nuevo-page',
  imports: [
    ReactiveFormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule, MatProgressBarModule,
    MatSelectModule,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="encabezado">
      <div>
        <h1>Nuevo caso</h1>
        <p>Cuéntanos qué pasa. Un analista te responderá en este mismo caso.</p>
      </div>
    </header>

    @if (enviando()) {
      <mat-progress-bar mode="indeterminate" aria-label="Registrando el caso" />
    }

    <form class="formulario" [formGroup]="formulario" (ngSubmit)="enviar()" novalidate>
      <mat-form-field appearance="outline">
        <mat-label>Título</mat-label>
        <input matInput formControlName="titulo" maxlength="120" placeholder="Ej.: No puedo anular una factura" />
        <mat-hint align="end">{{ formulario.controls.titulo.value.length }}/120</mat-hint>
        @if (formulario.controls.titulo.hasError('required')) {
          <mat-error>Escribe un título para el caso.</mat-error>
        } @else if (formulario.controls.titulo.hasError('minlength')) {
          <mat-error>El título debe tener al menos 5 caracteres.</mat-error>
        }
      </mat-form-field>

      <mat-form-field appearance="outline">
        <mat-label>Descripción</mat-label>
        <textarea
          matInput formControlName="descripcion" rows="6" maxlength="2000"
          placeholder="Qué intentabas hacer, qué pasó y qué mensaje viste"
        ></textarea>
        <mat-hint align="end">{{ formulario.controls.descripcion.value.length }}/2000</mat-hint>
        @if (formulario.controls.descripcion.hasError('required')) {
          <mat-error>Describe el problema para poder ayudarte.</mat-error>
        } @else if (formulario.controls.descripcion.hasError('minlength')) {
          <mat-error>La descripción debe tener al menos 10 caracteres.</mat-error>
        }
      </mat-form-field>

      <mat-form-field appearance="outline">
        <mat-label>Prioridad</mat-label>
        <mat-select formControlName="prioridad">
          @for (prioridad of prioridades; track prioridad) {
            <mat-option [value]="prioridad">{{ etiquetas[prioridad] }}</mat-option>
          }
        </mat-select>
      </mat-form-field>

      @if (error(); as mensaje) {
        <p class="aviso aviso--error" role="alert">{{ mensaje }}</p>
      }

      <div class="formulario__acciones">
        <a mat-button routerLink="/casos">Cancelar</a>
        <button mat-flat-button type="submit" [disabled]="enviando()">Registrar caso</button>
      </div>
    </form>
  `,
})
export class CasoNuevoPage {
  private readonly api = inject(CasosApi);
  private readonly router = inject(Router);

  protected readonly prioridades = PRIORIDADES;
  protected readonly etiquetas = ETIQUETA_PRIORIDAD;
  protected readonly enviando = signal(false);
  protected readonly error = signal<string | null>(null);

  // Mismas reglas que valida la API (CrearCasoValidador): el servidor sigue siendo la autoridad.
  protected readonly formulario = inject(FormBuilder).nonNullable.group({
    titulo: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(120)]],
    descripcion: ['', [Validators.required, Validators.minLength(10), Validators.maxLength(2000)]],
    prioridad: ['Media' as Prioridad, Validators.required],
  });

  protected enviar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }
    this.enviando.set(true);
    this.error.set(null);
    this.api.crear(this.formulario.getRawValue()).subscribe({
      next: (caso) => void this.router.navigate(['/casos', caso.id]),
      error: (e: unknown) => {
        this.error.set(mensajeDeError(e));
        this.enviando.set(false);
      },
    });
  }
}
