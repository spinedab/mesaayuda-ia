import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { sesionDe } from '../../testing/datos';
import { authGuard, rolGuard } from './auth.guards';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('authInterceptor y guards', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  function configurar(rol: 'Cliente' | 'Analista' | null): void {
    sessionStorage.clear();
    if (rol) {
      sessionStorage.setItem('mesaayuda.sesion', JSON.stringify(sesionDe(rol)));
    }
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([{ path: 'login', children: [] }]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  }

  it('adjunta el JWT a las llamadas de la API', () => {
    configurar('Cliente');

    http.get('/api/casos').subscribe();

    expect(backend.expectOne('/api/casos').request.headers.get('Authorization')).toBe('Bearer token-Cliente');
  });

  it('no envía el token a otros orígenes ni al login', () => {
    configurar('Cliente');

    http.get('https://otro-servicio.test/datos').subscribe();
    http.post('/api/auth/login', {}).subscribe();

    expect(backend.expectOne('https://otro-servicio.test/datos').request.headers.has('Authorization')).toBe(false);
    expect(backend.expectOne('/api/auth/login').request.headers.has('Authorization')).toBe(false);
  });

  it('cierra la sesión cuando la API responde 401', () => {
    configurar('Cliente');
    const auth = TestBed.inject(AuthService);
    let fallo = false;

    http.get('/api/casos').subscribe({ error: () => (fallo = true) });
    backend.expectOne('/api/casos').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(fallo).toBe(true);
    expect(auth.autenticado()).toBe(false);
  });

  it('authGuard deja pasar con sesión y redirige al login sin ella', () => {
    configurar('Cliente');
    const conSesion = TestBed.runInInjectionContext(() => authGuard({} as never, { url: '/casos/1' } as never));
    expect(conSesion).toBe(true);

    TestBed.resetTestingModule();
    configurar(null);
    const sinSesion = TestBed.runInInjectionContext(() => authGuard({} as never, { url: '/casos/1' } as never));
    expect(String(sinSesion)).toBe('/login?volver=%2Fcasos%2F1');
  });

  it('rolGuard solo deja pasar a los roles indicados', () => {
    configurar('Analista');

    const soloCliente = TestBed.runInInjectionContext(() => rolGuard('Cliente')({} as never, {} as never));
    const soloAnalista = TestBed.runInInjectionContext(() => rolGuard('Analista')({} as never, {} as never));

    expect(String(soloCliente)).toBe('/casos');
    expect(soloAnalista).toBe(true);
  });
});
