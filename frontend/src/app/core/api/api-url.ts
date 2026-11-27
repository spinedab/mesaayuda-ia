import { InjectionToken } from '@angular/core';

/**
 * Base de la API. Por defecto es relativa: en desarrollo la resuelve el proxy de `ng serve`
 * y en Docker el nginx del portal, así el navegador nunca hace peticiones entre orígenes.
 */
export const API_URL = new InjectionToken<string>('API_URL', { providedIn: 'root', factory: () => '/api' });
