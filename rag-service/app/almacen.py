"""Almacén vectorial (FAISS) + índice léxico (BM25) con búsqueda híbrida por RRF."""
from __future__ import annotations

import json
from pathlib import Path

import faiss
import numpy as np
from rank_bm25 import BM25Okapi

from app.embeddings import Vectores, tokenizar_lexico
from app.modelos import Fragmento, FragmentoPuntuado

RRF_K = 60  # constante estándar de Reciprocal Rank Fusion


class AlmacenVectorial:
    """IndexFlatIP sobre vectores normalizados = similitud coseno exacta.

    Con cientos o pocos miles de fragmentos la búsqueda exacta tarda microsegundos;
    un índice aproximado (HNSW/IVF) solo añadiría error de recall (ver ADR 0002).
    """

    def __init__(self, fragmentos: list[Fragmento], vectores: Vectores, manifiesto: dict[str, object]) -> None:
        if len(fragmentos) != len(vectores):
            raise ValueError("Debe haber un vector por fragmento")
        self.fragmentos = fragmentos
        self.manifiesto = manifiesto
        self._vectores = vectores
        self._indice = faiss.IndexFlatIP(vectores.shape[1])
        self._indice.add(vectores)
        self._bm25 = BM25Okapi([tokenizar_lexico(f"{f.seccion} {f.texto}") for f in fragmentos])

    @property
    def dimension(self) -> int:
        return int(self._vectores.shape[1])

    def buscar(self, vector_pregunta: Vectores, pregunta: str, k: int, candidatos: int) -> list[FragmentoPuntuado]:
        """Híbrida: top-N vectorial + top-N BM25, fusionados por RRF; devuelve los k mejores."""
        n = min(candidatos, len(self.fragmentos))
        consulta = vector_pregunta.reshape(1, -1).astype(np.float32)
        _, indices = self._indice.search(consulta, n)
        orden_vectorial = [int(i) for i in indices[0] if i >= 0]

        puntajes_bm25 = self._bm25.get_scores(tokenizar_lexico(pregunta))
        orden_bm25 = [int(i) for i in np.argsort(puntajes_bm25)[::-1][:n] if puntajes_bm25[i] > 0]

        fusion: dict[int, float] = {}
        for orden in (orden_vectorial, orden_bm25):
            for posicion, indice in enumerate(orden):
                fusion[indice] = fusion.get(indice, 0.0) + 1.0 / (RRF_K + posicion + 1)

        mejores = sorted(fusion, key=lambda i: fusion[i], reverse=True)[:k]
        cosenos = self._vectores[mejores] @ consulta[0]
        return [
            FragmentoPuntuado(self.fragmentos[i], round(float(max(coseno, 0.0)), 4), fusion[i])
            for i, coseno in zip(mejores, cosenos)
        ]

    # ---------- persistencia ----------
    def guardar(self, directorio: Path) -> None:
        directorio.mkdir(parents=True, exist_ok=True)
        np.save(directorio / "vectores.npy", self._vectores)
        (directorio / "fragmentos.json").write_text(
            json.dumps([f.a_dict() for f in self.fragmentos], ensure_ascii=False), encoding="utf-8"
        )
        (directorio / "manifiesto.json").write_text(json.dumps(self.manifiesto, indent=2), encoding="utf-8")

    @classmethod
    def cargar(cls, directorio: Path) -> AlmacenVectorial | None:
        try:
            manifiesto = json.loads((directorio / "manifiesto.json").read_text(encoding="utf-8"))
            crudos = json.loads((directorio / "fragmentos.json").read_text(encoding="utf-8"))
            vectores = np.load(directorio / "vectores.npy")
        except FileNotFoundError:
            return None
        return cls([Fragmento(**c) for c in crudos], vectores, manifiesto)
