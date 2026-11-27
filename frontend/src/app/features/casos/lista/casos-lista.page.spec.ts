import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { CasosApi } from '../../../core/api/casos.api';
import { AuthService } from '../../../core/auth/auth.service';
import { CasoResumen, EstadoCaso, Paginado } from '../../../core/modelos';
import { casoResumen, pagina } from '../../../testing/datos';
import { CasosListaPage } from './casos-lista.page';
import { CasosStore } from './casos.store';

/** Doble de la API: registra cada llamada y devuelve lo que el test programe. */
class CasosApiFalsa {
  llamadas: { pagina: number; tamano: number; estado: EstadoCaso | null }[] = [];
  respuesta: () => Observable<Paginado<CasoResumen>> = () => of(pagina([]));

  listar(numero: number, tamano: number, estado: EstadoCaso | null): Observable<Paginado<CasoResumen>> {
    this.llamadas.push({ pagina: numero, tamano, estado });
    return this.respuesta();
  }
}

describe('CasosListaPage', () => {
  let api: CasosApiFalsa;
  let fixture: ComponentFixture<CasosListaPage>;
  const esAnalista = signal(false);

  async function montar(): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      imports: [CasosListaPage],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        { provide: CasosApi, useValue: api },
        { provide: AuthService, useValue: { esAnalista } },
      ],
    });
    fixture = TestBed.createComponent(CasosListaPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    api = new CasosApiFalsa();
    esAnalista.set(false);
  });

  it('pide la primera página y muestra una fila por caso', async () => {
    api.respuesta = () => of(pagina([casoResumen(), casoResumen({ id: 'c2', titulo: 'El cierre no cuadra', estado: 'EnProceso' })]));

    const dom = await montar();

    expect(api.llamadas).toEqual([{ pagina: 1, tamano: 10, estado: null }]);
    const filas = dom.querySelectorAll('tr[mat-row]');
    expect(filas.length).toBe(2);
    expect(filas[1].textContent).toContain('El cierre no cuadra');
    expect(filas[1].textContent).toContain('En proceso');
    expect(dom.querySelector('h1')?.textContent).toContain('Mis casos');
  });

  it('el cliente ve el botón "Nuevo caso" y no la columna de cliente; el analista al revés', async () => {
    api.respuesta = () => of(pagina([casoResumen({ sugerenciasPendientes: 1 })]));

    const dom = await montar();
    expect(dom.querySelector('a[routerLink="/casos/nuevo"]')).not.toBeNull();
    expect(dom.querySelectorAll('th').length).toBe(5);

    esAnalista.set(true);
    await fixture.whenStable();
    expect(dom.querySelector('a[routerLink="/casos/nuevo"]')).toBeNull();
    expect(dom.querySelectorAll('th').length).toBe(6);
    expect(dom.querySelector('h1')?.textContent).toContain('Todos los casos');
    expect(dom.textContent).toContain('IA por revisar');
  });

  it('al filtrar por estado vuelve a la página 1 y recarga con el filtro', async () => {
    api.respuesta = () => of(pagina([casoResumen()], 30));
    await montar();
    const store = fixture.debugElement.injector.get(CasosStore);

    store.irAPagina(3, 10);
    store.filtrarPorEstado('Resuelto');
    await fixture.whenStable();

    expect(api.llamadas.at(-1)).toEqual({ pagina: 1, tamano: 10, estado: 'Resuelto' });
    expect(store.pagina()).toBe(1);
  });

  it('muestra un mensaje amigable y permite reintentar cuando la API falla', async () => {
    api.respuesta = () => throwError(() => new HttpErrorResponse({ status: 0 }));

    const dom = await montar();

    const alerta = dom.querySelector('[role="alert"]');
    expect(alerta?.textContent).toContain('No pudimos conectar con el servidor');
    expect(dom.querySelector('table')).toBeNull();

    api.respuesta = () => of(pagina([casoResumen()]));
    alerta?.querySelector('button')?.click();
    await fixture.whenStable();

    expect(dom.querySelector('[role="alert"]')).toBeNull();
    expect(dom.querySelectorAll('tr[mat-row]').length).toBe(1);
  });

  it('explica el estado vacío en vez de mostrar una tabla sin filas', async () => {
    const dom = await montar();

    expect(dom.querySelector('table')).toBeNull();
    expect(dom.textContent).toContain('Aún no has registrado casos');
  });
});
