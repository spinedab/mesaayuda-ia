"""Puerto de embeddings y sus adaptadores (Ollama local y hashing determinista)."""
from __future__ import annotations

import hashlib
import re
import unicodedata
from collections import OrderedDict
from typing import Protocol

import httpx
import numpy as np
from numpy.typing import NDArray

from app.config import Ajustes

Vectores = NDArray[np.float32]


class Embedder(Protocol):
    nombre: str

    def embeber(self, textos: list[str]) -> Vectores:
        """Devuelve una matriz (n, d) con vectores normalizados (norma L2 = 1)."""
        ...


def _normalizar(matriz: Vectores) -> Vectores:
    normas = np.linalg.norm(matriz, axis=1, keepdims=True)
    normas[normas == 0] = 1.0
    return (matriz / normas).astype(np.float32)


def tokenizar(texto: str) -> list[str]:
    """Minúsculas sin tildes; compartido por BM25 y el embedder de hashing."""
    plano = unicodedata.normalize("NFD", texto.lower())
    plano = "".join(c for c in plano if unicodedata.category(c) != "Mn")
    return re.findall(r"[a-z0-9ñ]{2,}", plano)


# Palabras vacías (es/en): sin esto, en preguntas largas BM25 puntúa por "una", "el", "no"…
PALABRAS_VACIAS = frozenset(
    "a al algo ante antes asi aun aunque cada como con contra cual cuando de del desde donde dos el ella ellas "
    "ellos en entre era es esa ese eso esta estan estas este esto estos fue ha han hasta hay la las le les lo los "
    "mas me mi mis muy ni no nos o os otra otro para pero por porque que quien se sea ser si sin sobre solo son su "
    "sus tambien te tiene tu tus un una uno unas unos ya yo "
    "the an and are as at be by for from in is it of on or that this to was with you your".split()
)


def tokenizar_lexico(texto: str) -> list[str]:
    """Tokens para BM25: sin tildes y sin palabras vacías."""
    return [t for t in tokenizar(texto) if t not in PALABRAS_VACIAS]


class EmbedderOllama:
    """Embeddings locales con Ollama (por defecto bge-m3: multilingüe, 1024 dimensiones)."""

    def __init__(self, url: str, modelo: str, lote: int = 32) -> None:
        self.nombre = f"ollama:{modelo}"
        self._modelo = modelo
        self._lote = lote
        self._cliente = httpx.Client(base_url=url, timeout=120.0)

    def embeber(self, textos: list[str]) -> Vectores:
        vectores: list[list[float]] = []
        for inicio in range(0, len(textos), self._lote):
            respuesta = self._cliente.post(
                "/api/embed", json={"model": self._modelo, "input": textos[inicio : inicio + self._lote]}
            )
            respuesta.raise_for_status()
            vectores.extend(respuesta.json()["embeddings"])
        return _normalizar(np.asarray(vectores, dtype=np.float32))


class EmbedderHash:
    """Bolsa de palabras con hashing: sin modelos ni red. Para pruebas y modo demo sin Ollama.

    No captura semántica (solo coincidencia léxica); está detrás de la misma interfaz
    para que las pruebas sean deterministas y el servicio arranque en cualquier máquina.
    """

    def __init__(self, dimension: int = 512) -> None:
        self.nombre = f"hash:{dimension}"
        self._dimension = dimension

    def embeber(self, textos: list[str]) -> Vectores:
        matriz = np.zeros((len(textos), self._dimension), dtype=np.float32)
        for fila, texto in enumerate(textos):
            for token in tokenizar_lexico(texto):  # sin palabras vacías: no inflan la similitud
                indice = int.from_bytes(hashlib.md5(token.encode()).digest()[:4], "big")  # noqa: S324
                matriz[fila, indice % self._dimension] += 1.0
        return _normalizar(matriz)


class EmbedderConCache:
    """Decorador LRU: las preguntas repetidas no vuelven a pagar el embedding."""

    def __init__(self, interno: Embedder, capacidad: int = 2048) -> None:
        self.nombre = interno.nombre
        self._interno = interno
        self._capacidad = capacidad
        self._cache: OrderedDict[str, Vectores] = OrderedDict()
        self.aciertos = 0

    def embeber(self, textos: list[str]) -> Vectores:
        faltantes = [t for t in dict.fromkeys(textos) if t not in self._cache]
        self.aciertos += len(textos) - len(faltantes)
        if faltantes:
            for texto, vector in zip(faltantes, self._interno.embeber(faltantes)):
                self._cache[texto] = vector
        salida = np.vstack([self._cache[t] for t in textos])
        for texto in textos:
            self._cache.move_to_end(texto)
        while len(self._cache) > self._capacidad:
            self._cache.popitem(last=False)
        return salida


def ollama_tiene(url: str, modelo: str) -> bool:
    """True si Ollama responde en `url` y tiene descargado `modelo` (con o sin etiqueta)."""
    try:
        respuesta = httpx.get(f"{url.rstrip('/')}/api/tags", timeout=3.0)
        respuesta.raise_for_status()
        nombres = [m.get("name", "") for m in respuesta.json().get("models", [])]
    except (httpx.HTTPError, ValueError):
        return False
    return any(n == modelo or n.split(":")[0] == modelo for n in nombres)


def crear_embedder(ajustes: Ajustes) -> Embedder:
    proveedor = ajustes.proveedor_embeddings
    if proveedor == "auto":
        proveedor = "ollama" if ollama_tiene(ajustes.ollama_url, ajustes.modelo_embeddings) else "hash"
    base: Embedder
    if proveedor == "ollama":
        base = EmbedderOllama(ajustes.ollama_url, ajustes.modelo_embeddings)
    else:
        base = EmbedderHash()
    return EmbedderConCache(base)
