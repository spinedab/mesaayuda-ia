import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { API_URL } from '../api/api-url';
import { AuthService } from './auth.service';

/**
 * Adjunta el JWT solo a las llamadas de nuestra API (nunca a terceros) y, si la API
 * responde 401 con sesión iniciada, la cierra y lleva al usuario al inicio de sesión.
 */
export const authInterceptor: HttpInterceptorFn = (peticion, siguiente) => {
  const auth = inject(AuthService);
  const api = inject(API_URL);
  const esApi = peticion.url.startsWith(api);
  const esLogin = peticion.url.endsWith('/auth/login');
  const token = esApi && !esLogin ? auth.token() : null;

  const conToken = token ? peticion.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : peticion;

  return siguiente(conToken).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && esApi && !esLogin) {
        auth.cerrarSesion();
      }
      return throwError(() => error);
    }),
  );
};
