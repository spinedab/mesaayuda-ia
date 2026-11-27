import { Routes } from '@angular/router';
import { authGuard, invitadoGuard } from './core/auth/auth.guards';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Iniciar sesión · MesaAyuda IA',
    canActivate: [invitadoGuard],
    loadComponent: () => import('./features/auth/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'casos',
    canActivate: [authGuard],
    // Lazy loading: el área de casos (y Angular Material de sus pantallas) no viaja en el bundle inicial.
    loadChildren: () => import('./features/casos/casos.routes').then((m) => m.CASOS_ROUTES),
  },
  { path: '', pathMatch: 'full', redirectTo: 'casos' },
  { path: '**', redirectTo: 'casos' },
];
