import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { sesionDe } from '../../testing/datos';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  function crear(): { auth: AuthService; http: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideRouter([{ path: 'login', children: [] }]), provideHttpClient(), provideHttpClientTesting()],
    });
    return { auth: TestBed.inject(AuthService), http: TestBed.inject(HttpTestingController) };
  }

  beforeEach(() => sessionStorage.clear());

  it('empieza sin sesión', () => {
    const { auth } = crear();

    expect(auth.autenticado()).toBe(false);
    expect(auth.rol()).toBeNull();
    expect(auth.token()).toBeNull();
  });

  it('al iniciar sesión guarda el token y expone el rol como signal', () => {
    const { auth, http } = crear();

    auth.iniciarSesion('analista@mesaayuda.test', 'secreta').subscribe();
    const peticion = http.expectOne('/api/auth/login');
    expect(peticion.request.body).toEqual({ email: 'analista@mesaayuda.test', password: 'secreta' });
    peticion.flush(sesionDe('Analista'));

    expect(auth.autenticado()).toBe(true);
    expect(auth.esAnalista()).toBe(true);
    expect(auth.usuario()?.nombre).toBe('Ana Analista');
    expect(auth.token()).toBe('token-Analista');
    expect(sessionStorage.getItem('mesaayuda.sesion')).toContain('token-Analista');
    http.verify();
  });

  it('restaura la sesión guardada al recargar la página', () => {
    sessionStorage.setItem('mesaayuda.sesion', JSON.stringify(sesionDe('Cliente')));

    const { auth } = crear();

    expect(auth.rol()).toBe('Cliente');
    expect(auth.esAnalista()).toBe(false);
  });

  it('descarta una sesión cuyo token ya expiró', () => {
    sessionStorage.setItem('mesaayuda.sesion', JSON.stringify(sesionDe('Cliente', -5)));

    const { auth } = crear();

    expect(auth.autenticado()).toBe(false);
    expect(auth.token()).toBeNull();
  });

  it('al cerrar sesión borra el token y el almacenamiento', () => {
    sessionStorage.setItem('mesaayuda.sesion', JSON.stringify(sesionDe('Cliente')));
    const { auth } = crear();

    auth.cerrarSesion();

    expect(auth.autenticado()).toBe(false);
    expect(sessionStorage.getItem('mesaayuda.sesion')).toBeNull();
  });
});
