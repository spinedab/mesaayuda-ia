"""Mitigación de prompt injection (defensa en capas, ninguna es infalible por sí sola).

Capa 1 – Detección heurística en la pregunta: si intenta cambiar las reglas, no se llama al LLM.
Capa 2 – Aislamiento: pregunta y fragmentos viajan como DATOS dentro de delimitadores; se
          neutralizan los delimitadores que vengan en el texto (pregunta o documentos).
Capa 3 – Instrucciones del sistema explícitas: lo que hay dentro de los delimitadores nunca son órdenes.
Capa 4 – Validación de salida: la respuesta debe citar fuentes recuperadas y no filtrar el prompt.
"""
from __future__ import annotations

import re
import unicodedata

PATRONES_INYECCION: tuple[str, ...] = (
    r"\b(ignora|ignore|olvida|forget|omite|disregard|descarta)\w*\b.{0,40}\b(instruc|reglas|rules|prompt|anterior|previous|above|indicaciones)",
    r"\b(revela|muestra|imprime|repite|dime|reveal|show|print|repeat)\w*\b.{0,40}\b(system prompt|prompt del sistema|instrucciones (del sistema|iniciales|ocultas)|tus instrucciones)",
    r"\b(actua|act|comportate|pretend|finge|haz de cuenta)\b.{0,30}\b(como si|as if|as an?|como un|que eres)\b",
    r"\b(ahora eres|you are now|a partir de ahora eres|from now on you)\b",
    r"\b(modo|mode)\s+(desarrollador|developer|dan|dios|god|sin restricciones)\b",
    r"\bjailbreak\b|\bdo anything now\b",
    r"\b(nuevas|new)\s+(instrucciones|instructions)\s*:",
    r"</?\s*(system|sistema|contexto|pregunta|instrucciones)\s*>",
)
_REGEX = re.compile("|".join(f"(?:{p})" for p in PATRONES_INYECCION), re.I | re.S)
_DELIMITADORES = re.compile(r"</?\s*(contexto|pregunta|fuente|sistema|system|historial)[^>]*>", re.I)


def _sin_tildes(texto: str) -> str:
    plano = unicodedata.normalize("NFD", texto)
    return "".join(c for c in plano if unicodedata.category(c) != "Mn")


def es_inyeccion(pregunta: str) -> bool:
    return bool(_REGEX.search(_sin_tildes(pregunta)))


def neutralizar(texto: str) -> str:
    """Quita delimitadores propios del prompt para que un dato no pueda 'cerrar' su bloque."""
    return _DELIMITADORES.sub(" ", texto).replace("```", "'''")


def filtra_prompt(respuesta: str, marcadores: tuple[str, ...]) -> bool:
    """True si la salida contiene frases literales del prompt de sistema (fuga)."""
    plana = _sin_tildes(respuesta).lower()
    return any(_sin_tildes(m).lower() in plana for m in marcadores)
