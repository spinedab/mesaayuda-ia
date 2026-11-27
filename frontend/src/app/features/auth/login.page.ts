import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from '../../core/auth/auth.service';
import { mensajeDeError } from '../../core/errores';

@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule, MatButtonModule, MatCardModule, MatFormFieldModule, MatInputModule, MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="login">
      <mat-card>
        @if (enviando()) {
          <mat-progress-bar mode="indeterminate" aria-label="Iniciando sesión" />
        }
        <mat-card-header>
          <mat-card-title><h1>MesaAyuda IA</h1></mat-card-title>
          <mat-card-subtitle>Inicia sesión para ver tus casos de soporte</mat-card-subtitle>
        </mat-card-header>
        <mat-card-content>
          <form [formGroup]="formulario" (ngSubmit)="enviar()" novalidate>
            <mat-form-field appearance="outline">
              <mat-label>Correo</mat-label>
              <input matInput type="email" formControlName="email" autocomplete="username" />
              @if (formulario.controls.email.hasError('required')) {
                <mat-error>Ingresa tu correo.</mat-error>
              } @else if (formulario.controls.email.hasError('email')) {
                <mat-error>El correo no tiene un formato válido.</mat-error>
              }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Contraseña</mat-label>
              <input matInput type="password" formControlName="password" autocomplete="current-password" />
              @if (formulario.controls.password.hasError('required')) {
                <mat-error>Ingresa tu contraseña.</mat-error>
              }
            </mat-form-field>

            @if (error(); as mensaje) {
              <p class="aviso aviso--error" role="alert">{{ mensaje }}</p>
            }

            <button mat-flat-button type="submit" [disabled]="enviando()">Iniciar sesión</button>
          </form>
        </mat-card-content>
      </mat-card>
    </main>
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly ruta = inject(ActivatedRoute);

  protected readonly enviando = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly formulario = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  protected enviar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }
    const { email, password } = this.formulario.getRawValue();
    this.enviando.set(true);
    this.error.set(null);
    this.auth.iniciarSesion(email, password).subscribe({
      next: () => void this.router.navigateByUrl(this.ruta.snapshot.queryParamMap.get('volver') ?? '/casos'),
      error: (e: unknown) => {
        this.error.set(mensajeDeError(e));
        this.enviando.set(false);
      },
    });
  }
}
