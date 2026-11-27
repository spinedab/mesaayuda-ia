import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CasoDetalle, CasoResumen, EstadoCaso, NuevoCaso, Paginado, Respuesta } from '../modelos';
import { API_URL } from './api-url';

/** Acceso HTTP a la API de casos. Sin estado: el estado vive en los stores de cada pantalla. */
@Injectable({ providedIn: 'root' })
export class CasosApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(API_URL)}/casos`;

  listar(pagina: number, tamano: number, estado: EstadoCaso | null): Observable<Paginado<CasoResumen>> {
    let params = new HttpParams().set('pagina', pagina).set('tamano', tamano);
    if (estado) {
      params = params.set('estado', estado);
    }
    return this.http.get<Paginado<CasoResumen>>(this.base, { params });
  }

  obtener(id: string): Observable<CasoDetalle> {
    return this.http.get<CasoDetalle>(`${this.base}/${id}`);
  }

  crear(caso: NuevoCaso): Observable<CasoDetalle> {
    return this.http.post<CasoDetalle>(this.base, caso);
  }

  cambiarEstado(id: string, estado: EstadoCaso): Observable<CasoDetalle> {
    return this.http.patch<CasoDetalle>(`${this.base}/${id}/estado`, { estado });
  }

  responder(id: string, texto: string): Observable<Respuesta> {
    return this.http.post<Respuesta>(`${this.base}/${id}/respuestas`, { texto });
  }

  /** Variante sin streaming; se usa como respaldo si el navegador no soporta lectura por flujo. */
  pedirSugerencia(id: string): Observable<Respuesta> {
    return this.http.post<Respuesta>(`${this.base}/${id}/sugerencia`, null);
  }

  aprobar(id: string, respuestaId: string, texto: string | null): Observable<Respuesta> {
    return this.http.post<Respuesta>(`${this.base}/${id}/respuestas/${respuestaId}/aprobar`, { texto });
  }

  descartar(id: string, respuestaId: string): Observable<Respuesta> {
    return this.http.post<Respuesta>(`${this.base}/${id}/respuestas/${respuestaId}/descartar`, null);
  }
}
