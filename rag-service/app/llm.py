"""Puerto de generación y sus adaptadores (Ollama local y mock extractivo)."""
from __future__ import annotations

import json
import re
from collections.abc import Iterator
from dataclasses import dataclass
from typing import Protocol

import httpx

from app.config import Ajustes
from app.embeddings import ollama_tiene, tokenizar_lexico
from app.prompt import FRASE_NO_SE


@dataclass
class Uso:
    tokens_prompt: int = 0
    tokens_respuesta: int = 0

    @property
    def total(self) -> int:
        return self.tokens_prompt + self.tokens_respuesta


class ErrorLLM(RuntimeError):
    """El proveedor de generación no respondió; la API lo traduce a 503."""


class LLM(Protocol):
    nombre: str

    def generar_stream(self, mensajes: list[dict[str, str]], max_tokens: int, uso: Uso) -> Iterator[str]:
        """Emite la respuesta por trozos y deja el conteo de tokens en `uso` al terminar."""
        ...


class LLMOllama:
    def __init__(self, url: str, modelo: str, timeout: float) -> None:
        self.nombre = f"ollama:{modelo}"
        self._modelo = modelo
        self._cliente = httpx.Client(base_url=url, timeout=httpx.Timeout(timeout, connect=5.0))

    def generar_stream(self, mensajes: list[dict[str, str]], max_tokens: int, uso: Uso) -> Iterator[str]:
        cuerpo = {
            "model": self._modelo,
            "messages": mensajes,
            "stream": True,
            "think": False,
            # temperatura 0: respuestas reproducibles y menos propensas a "rellenar" huecos
            "options": {"temperature": 0, "num_predict": max_tokens, "num_ctx": 4096},
        }
        try:
            with self._cliente.stream("POST", "/api/chat", json=cuerpo) as respuesta:
                if respuesta.status_code == 400:  # modelos sin soporte de "think"
                    cuerpo.pop("think")
                    yield from self._reintentar(cuerpo, uso)
                    return
                respuesta.raise_for_status()
                yield from self._leer(respuesta, uso)
        except httpx.HTTPError as error:
            raise ErrorLLM(f"Ollama no disponible: {error}") from error

    def _reintentar(self, cuerpo: dict[str, object], uso: Uso) -> Iterator[str]:
        with self._cliente.stream("POST", "/api/chat", json=cuerpo) as respuesta:
            respuesta.raise_for_status()
            yield from self._leer(respuesta, uso)

    @staticmethod
    def _leer(respuesta: httpx.Response, uso: Uso) -> Iterator[str]:
        for linea in respuesta.iter_lines():
            if not linea:
                continue
            evento = json.loads(linea)
            trozo = evento.get("message", {}).get("content", "")
            if trozo:
                yield trozo
            if evento.get("done"):
                uso.tokens_prompt = int(evento.get("prompt_eval_count", 0))
                uso.tokens_respuesta = int(evento.get("eval_count", 0))


class LLMMock:
    """Generador extractivo sin modelo: elige las frases del contexto más parecidas a la pregunta.

    Permite levantar y probar toda la solución sin Ollama ni llaves. No "razona":
    copia frases literales de las fuentes y las cita, así que nunca alucina.
    """

    nombre = "mock:extractivo"

    def generar_stream(self, mensajes: list[dict[str, str]], max_tokens: int, uso: Uso) -> Iterator[str]:
        usuario = mensajes[-1]["content"]
        pregunta = re.search(r"<pregunta>\n(.*?)\n</pregunta>", usuario, re.S)
        terminos = set(tokenizar_lexico(pregunta.group(1) if pregunta else ""))
        candidatas: list[tuple[int, int, str]] = []
        for n, texto in re.findall(r'<fuente n="(\d+)"[^\n]*>\n(.*?)\n</fuente>', usuario, re.S):
            for frase in re.split(r"(?<=[.!?])\s+|\n+", texto):
                solape = len(terminos & set(tokenizar_lexico(frase)))
                if solape >= 2 and len(frase) > 30:
                    candidatas.append((solape, int(n), frase.strip()))
        candidatas.sort(key=lambda c: -c[0])
        respuesta = " ".join(f"{frase} [{n}]" for _, n, frase in candidatas[:3]) or FRASE_NO_SE
        uso.tokens_prompt = sum(len(m["content"]) for m in mensajes) // 4  # aproximación 4 car/token
        uso.tokens_respuesta = len(respuesta) // 4
        for palabra in re.findall(r"\S+\s*", respuesta):
            yield palabra


def crear_llm(ajustes: Ajustes) -> LLM:
    proveedor = ajustes.proveedor_llm
    if proveedor == "auto":
        proveedor = "ollama" if ollama_tiene(ajustes.ollama_url, ajustes.modelo_llm) else "mock"
    if proveedor == "ollama":
        return LLMOllama(ajustes.ollama_url, ajustes.modelo_llm, ajustes.timeout_llm_segundos)
    return LLMMock()
