"""Fixtures: corpus mínimo en disco, embeddings de hashing y LLM mock (sin red ni modelos)."""
from __future__ import annotations

from collections.abc import Iterator
from pathlib import Path

import pytest

from app.config import Ajustes
from app.embeddings import EmbedderHash
from app.ingesta.pipeline import ingestar
from app.llm import LLMMock, Uso
from app.servicio import ServicioRag

FACTURAS = """# Facturas

## Anular una factura

Para anular una factura validada debe emitir una nota de crédito desde la factura original.
La nota de crédito revierte el asiento contable de la factura.

## Pagos

Para registrar un pago parcial haga clic en Registrar pago e indique el importe recibido.
"""

CIERRE = """# Cierre contable

## Fecha de bloqueo

Antes del cierre contable configure la fecha de bloqueo en el último día del año fiscal.
El año fiscal termina el 31 de diciembre de forma predeterminada.
"""


class LLMEspia(LLMMock):
    def __init__(self) -> None:
        self.llamadas = 0

    def generar_stream(self, mensajes: list[dict[str, str]], max_tokens: int, uso: Uso) -> Iterator[str]:
        self.llamadas += 1
        yield from super().generar_stream(mensajes, max_tokens, uso)


@pytest.fixture
def ajustes(tmp_path: Path) -> Ajustes:
    corpus = tmp_path / "corpus"
    corpus.mkdir()
    (corpus / "facturas.md").write_text(FACTURAS, encoding="utf-8")
    (corpus / "cierre.md").write_text(CIERRE, encoding="utf-8")
    return Ajustes(
        corpus_dir=corpus, indice_dir=tmp_path / "indice", proveedor_embeddings="hash",
        proveedor_llm="mock", chunk_tamano=300, chunk_solapamiento=40, umbral_similitud_hash=0.1,
        top_k=2, api_key="secreta", _env_file=None,  # type: ignore[call-arg]
    )


@pytest.fixture
def llm() -> LLMEspia:
    return LLMEspia()


@pytest.fixture
def servicio(ajustes: Ajustes, llm: LLMEspia) -> ServicioRag:
    embedder = EmbedderHash()
    almacen, _ = ingestar(ajustes, embedder)
    return ServicioRag(ajustes, embedder, llm, almacen)
