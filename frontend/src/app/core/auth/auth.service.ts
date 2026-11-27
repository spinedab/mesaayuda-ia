import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { API_URL } from '../api/api-url';
import { Rol, Sesion } from '../modelos';

const CLAVE = 'mesaayuda.sesion';

/** Estado de autenticación con Signals. La sesión vive en sessionStorage (se borra al cerrar la pestaña). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly api = inject(API_URL);

  private readonly _sesion = signal<Sesion | null>(leerSesion());

  readonly usuario = computed(() => this._sesion()?.usuario ?? null);
  readonly autenticado = computed(() => this._sesion() !== null);
  readonly rol = computed<Rol | null>(() => this.usuario()?.rol ?? null);
  readonly esAnalista = computed(() => this.rol() === 'Analista');

  /** Token vigente o null. Si ya expiró se descarta la sesión. */
  token(): string | null {
    const sesion = this._sesion();
    if (!sesion) {
      return null;
    }
    if (new Date(sesion.expira).getTime() <= Date.now()) {
      this.limpiar();
      return null;
    }
    return sesion.token;
  }

  iniciarSesion(email: string, password: string): Observable<Sesion> {
    return this.http.post<Sesion>(`${this.api}/auth/login`, { email, password }).pipe(
      tap((sesion) => {
        sessionStorage.setItem(CLAVE, JSON.stringify(sesion));
        this._sesion.set(sesion);
      }),
    );
  }

  cerrarSesion(): void {
    this.limpiar();
    void this.router.navigate(['/login']);
  }

  private limpiar(): void {
    sessionStorage.removeItem(CLAVE);
    this._sesion.set(null);
  }
}

function leerSesion(): Sesion | null {
  try {
    const cruda = sessionStorage.getItem(CLAVE);
    const sesion = cruda ? (JSON.parse(cruda) as Sesion) : null;
    return sesion && new Date(sesion.expira).getTime() > Date.now() ? sesion : null;
  } catch {
    return null;
  }
}
