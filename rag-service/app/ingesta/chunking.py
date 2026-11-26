"""Chunking consciente de la estructura.

Estrategia (justificada en docs/adr/0003):
1. La frontera primaria es la sección (encabezado en Markdown, página en PDF): un
   procedimiento ("Emitir una nota de crédito") casi siempre vive dentro de una sección.
2. Las secciones que exceden `tamano` se parten por párrafo -> línea -> frase, nunca a
   mitad de palabra, con `solapamiento` entre trozos para no perder pasos consecutivos.
3. Las secciones muy cortas se fusionan con la siguiente del mismo documento para no
   indexar trozos sin contenido (un título y una línea).
"""
from __future__ import annotations

import hashlib
import re

from app.ingesta.lectores import Seccion
from app.modelos import Fragmento

SEPARADORES = ("\n\n", "\n", ". ", " ")
MINIMO_UTIL = 200  # caracteres; por debajo se fusiona con la sección siguiente


def _partir(texto: str, tamano: int, separadores: tuple[str, ...] = SEPARADORES) -> list[str]:
    if len(texto) <= tamano:
        return [texto]
    if not separadores:
        return [texto[i : i + tamano] for i in range(0, len(texto), tamano)]
    separador, resto = separadores[0], separadores[1:]
    piezas: list[str] = []
    actual = ""
    for parte in texto.split(separador):
        candidata = f"{actual}{separador}{parte}" if actual else parte
        if len(candidata) <= tamano:
            actual = candidata
            continue
        if actual:
            piezas.append(actual)
        if len(parte) > tamano:
            *completas, actual = _partir(parte, tamano, resto)
            piezas.extend(completas)
        else:
            actual = parte
    if actual:
        piezas.append(actual)
    return piezas


def _con_solapamiento(piezas: list[str], solapamiento: int) -> list[str]:
    if solapamiento <= 0:
        return piezas
    resultado = piezas[:1]
    for anterior, actual in zip(piezas, piezas[1:]):
        cola = anterior[-solapamiento:]
        corte = re.search(r"[\s]", cola)  # empieza en frontera de palabra
        cola = cola[corte.end() :] if corte else cola
        resultado.append(f"{cola} {actual}".strip())
    return resultado


def _fusionar_cortas(secciones: list[Seccion], tamano: int) -> list[Seccion]:
    fusionadas: list[Seccion] = []
    pendiente: Seccion | None = None
    for seccion in secciones:
        if pendiente and pendiente.documento == seccion.documento and pendiente.pagina == seccion.pagina:
            if len(pendiente.texto) + len(seccion.texto) <= tamano:
                seccion = Seccion(
                    seccion.documento,
                    pendiente.titulo,
                    seccion.pagina,
                    f"{pendiente.texto}\n\n{seccion.titulo.split(' > ')[-1]}\n{seccion.texto}",
                )
            else:
                fusionadas.append(pendiente)
        elif pendiente:
            fusionadas.append(pendiente)
        pendiente = None
        if len(seccion.texto) < MINIMO_UTIL:
            pendiente = seccion
        else:
            fusionadas.append(seccion)
    if pendiente:
        fusionadas.append(pendiente)
    return fusionadas


def fragmentar(secciones: list[Seccion], tamano: int, solapamiento: int) -> list[Fragmento]:
    if solapamiento >= tamano:
        raise ValueError("El solapamiento debe ser menor que el tamaño del fragmento")
    fragmentos: list[Fragmento] = []
    for seccion in _fusionar_cortas(secciones, tamano):
        piezas = _con_solapamiento(_partir(seccion.texto, tamano), solapamiento)
        for indice, texto in enumerate(piezas):
            base = f"{seccion.documento}|{seccion.titulo}|{seccion.pagina}|{indice}|{texto}"
            fragmentos.append(
                Fragmento(
                    id=hashlib.sha1(base.encode()).hexdigest()[:12],  # noqa: S324 (id, no seguridad)
                    documento=seccion.documento,
                    seccion=seccion.titulo,
                    pagina=seccion.pagina,
                    texto=texto.strip(),
                )
            )
    return fragmentos


def texto_para_embedding(fragmento: Fragmento) -> str:
    """Antepone la ruta de títulos: da contexto al vector sin alterar el texto citado."""
    return f"{fragmento.seccion}\n{fragmento.texto}"
