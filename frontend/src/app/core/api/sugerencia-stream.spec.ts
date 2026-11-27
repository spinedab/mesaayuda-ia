import { interpretar } from './sugerencia-stream';

describe('interpretar (eventos SSE de la sugerencia)', () => {
  it('convierte un token en texto', () => {
    expect(interpretar('event: token\ndata: {"texto":"Hola "}')).toEqual({ tipo: 'token', texto: 'Hola ' });
  });

  it('convierte las fuentes', () => {
    const evento = interpretar('event: fuentes\ndata: [{"documento":"a.md","puntaje":0.7}]');

    expect(evento?.tipo).toBe('fuentes');
  });

  it('ignora bloques incompletos o desconocidos', () => {
    expect(interpretar(': comentario keep-alive')).toBeNull();
    expect(interpretar('event: otro\ndata: {}')).toBeNull();
  });

  it('convierte el evento de error en una excepción con mensaje para el usuario', () => {
    expect(() => interpretar('event: error\ndata: {"detalle":"El asistente no está disponible"}')).toThrow();
  });
});
