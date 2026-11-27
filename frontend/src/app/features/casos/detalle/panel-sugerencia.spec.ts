import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { sugerencia } from '../../../testing/datos';
import { PanelSugerencia } from './panel-sugerencia';

describe('PanelSugerencia', () => {
  let fixture: ComponentFixture<PanelSugerencia>;
  let dom: HTMLElement;

  async function montar(puedeRevisar: boolean, datos = sugerencia()): Promise<void> {
    TestBed.configureTestingModule({ imports: [PanelSugerencia], providers: [provideZonelessChangeDetection()] });
    fixture = TestBed.createComponent(PanelSugerencia);
    fixture.componentRef.setInput('sugerencia', datos);
    fixture.componentRef.setInput('puedeRevisar', puedeRevisar);
    await fixture.whenStable();
    dom = fixture.nativeElement as HTMLElement;
  }

  it('muestra la respuesta sugerida con sus fuentes citadas', async () => {
    await montar(false);

    expect(dom.querySelector('.sugerencia__texto')?.textContent).toContain('Emite una nota de crédito');
    expect(dom.querySelector('app-fuentes-citadas')?.textContent).toContain('03-notas-de-credito-y-reembolsos.md');
  });

  it('quien no es analista no puede editar, aprobar ni descartar', async () => {
    await montar(false);

    expect(dom.querySelector('textarea')).toBeNull();
    expect(dom.querySelector('.accion-aprobar')).toBeNull();
    expect(dom.querySelector('.accion-descartar')).toBeNull();
  });

  it('el analista aprueba sin cambios y se emite null (se publica el texto de la IA)', async () => {
    await montar(true);
    const emitidos: (string | null)[] = [];
    fixture.componentInstance.aprobar.subscribe((texto) => emitidos.push(texto));

    dom.querySelector<HTMLButtonElement>('.accion-aprobar')?.click();

    expect(emitidos).toEqual([null]);
  });

  it('si el analista edita el texto, se emite su versión y el botón lo avisa', async () => {
    await montar(true);
    const emitidos: (string | null)[] = [];
    fixture.componentInstance.aprobar.subscribe((texto) => emitidos.push(texto));
    const editor = dom.querySelector<HTMLTextAreaElement>('textarea')!;

    editor.value = 'Texto corregido por el analista';
    editor.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    const boton = dom.querySelector<HTMLButtonElement>('.accion-aprobar')!;
    boton.click();

    expect(boton.textContent).toContain('Publicar versión editada');
    expect(emitidos).toEqual(['Texto corregido por el analista']);
  });

  it('advierte cuando la IA no encontró evidencia en los manuales', async () => {
    await montar(true, sugerencia({ anclada: false, motivoIa: 'sin_evidencia', fuentes: [] }));

    expect(dom.querySelector('[role="status"]')?.textContent).toContain('no encontró esta información');
    expect(dom.textContent).toContain('Sin fuentes');
  });
});
