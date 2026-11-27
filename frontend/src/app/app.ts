import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatToolbarModule } from '@angular/material/toolbar';
import { AuthService } from './core/auth/auth.service';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterOutlet, MatButtonModule, MatToolbarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a class="saltar" href="#contenido">Saltar al contenido</a>
    @if (auth.usuario(); as usuario) {
      <mat-toolbar>
        <a routerLink="/casos" class="marca">MesaAyuda IA</a>
        <span class="espaciador"></span>
        <span class="usuario">{{ usuario.nombre }} · {{ usuario.rol }}</span>
        <button mat-button type="button" (click)="auth.cerrarSesion()">Cerrar sesión</button>
      </mat-toolbar>
    }
    <div id="contenido" class="contenido" tabindex="-1">
      <router-outlet />
    </div>
  `,
})
export class App {
  protected readonly auth = inject(AuthService);
}
