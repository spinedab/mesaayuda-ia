"""Pipeline de ingesta: leer -> limpiar -> fragmentar -> embeber -> persistir."""
from __future__ import annotations

import hashlib
import time
from pathlib import Path

from app.almacen import AlmacenVectorial
from app.config import Ajustes
from app.embeddings import Embedder
from app.ingesta.chunking import fragmentar, texto_para_embedding
from app.ingesta.lectores import LECTORES, leer_corpus
from app.modelos import ResultadoIngesta


def huella_corpus(directorio: Path, ajustes: Ajustes, embedder: Embedder) -> str:
    """Cambia si cambia un archivo, el chunking o el modelo: evita re-embeber sin necesidad."""
    h = hashlib.sha256(f"{ajustes.chunk_tamano}|{ajustes.chunk_solapamiento}|{embedder.nombre}".encode())
    for ruta in sorted(directorio.iterdir()):
        if ruta.suffix.lower() in LECTORES:
            h.update(ruta.name.encode())
            h.update(ruta.read_bytes())
    return h.hexdigest()


def ingestar(
    ajustes: Ajustes, embedder: Embedder, forzar: bool = False
) -> tuple[AlmacenVectorial, ResultadoIngesta]:
    inicio = time.perf_counter()
    huella = huella_corpus(ajustes.corpus_dir, ajustes, embedder)

    existente = None if forzar else AlmacenVectorial.cargar(ajustes.indice_dir)
    if existente and existente.manifiesto.get("huella") == huella:
        return existente, _resultado(existente, embedder, True, inicio)

    secciones = leer_corpus(ajustes.corpus_dir)
    fragmentos = fragmentar(secciones, ajustes.chunk_tamano, ajustes.chunk_solapamiento)
    if not fragmentos:
        raise RuntimeError(f"El corpus en {ajustes.corpus_dir} no produjo fragmentos")
    vectores = embedder.embeber([texto_para_embedding(f) for f in fragmentos])
    manifiesto: dict[str, object] = {
        "huella": huella,
        "modelo_embeddings": embedder.nombre,
        "documentos": len({f.documento for f in fragmentos}),
        "fragmentos": len(fragmentos),
        "chunk_tamano": ajustes.chunk_tamano,
        "chunk_solapamiento": ajustes.chunk_solapamiento,
    }
    almacen = AlmacenVectorial(fragmentos, vectores, manifiesto)
    almacen.guardar(ajustes.indice_dir)
    return almacen, _resultado(almacen, embedder, False, inicio)


def _resultado(almacen: AlmacenVectorial, embedder: Embedder, omitida: bool, inicio: float) -> ResultadoIngesta:
    return ResultadoIngesta(
        documentos=len({f.documento for f in almacen.fragmentos}),
        fragmentos=len(almacen.fragmentos),
        modelo_embeddings=embedder.nombre,
        dimension=almacen.dimension,
        omitida=omitida,
        segundos=round(time.perf_counter() - inicio, 2),
    )
