import { Routes } from '@angular/router';
import { rolGuard } from '../../core/auth/auth.guards';

/** Rutas del área de casos. Todo el árbol se carga de forma diferida desde app.routes.ts. */
export const CASOS_ROUTES: Routes = [
  {
    path: '',
    title: 'Casos · MesaAyuda IA',
    loadComponent: () => import('./lista/casos-lista.page').then((m) => m.CasosListaPage),
  },
  {
    path: 'nuevo',
    title: 'Nuevo caso · MesaAyuda IA',
    // Los casos los registran los clientes; el analista los atiende.
    canActivate: [rolGuard('Cliente')],
    loadComponent: () => import('./nuevo/caso-nuevo.page').then((m) => m.CasoNuevoPage),
  },
  {
    path: ':id',
    title: 'Detalle del caso · MesaAyuda IA',
    loadComponent: () => import('./detalle/caso-detalle.page').then((m) => m.CasoDetallePage),
  },
];
