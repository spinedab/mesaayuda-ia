"""Evaluación del RAG:  python -m scripts.evaluar [--salida ../docs/evaluacion-rag.md]

Métricas (implementación propia, deterministas, sin LLM juez):
- hit_rate@k   : el documento esperado aparece entre los k fragmentos recuperados.
- mrr          : 1/posición del primer fragmento del documento esperado.
- fidelidad    : fracción de frases de la respuesta cuyos términos de contenido están
                 respaldados (>= 60 %) por los fragmentos recuperados. Aproxima "no inventa".
- exactitud    : fracción de preguntas cuya respuesta contiene las claves esperadas.
- abstención   : fracción de preguntas fuera de corpus / inyección en las que se abstuvo.

Limitación conocida: fidelidad y exactitud son léxicas; no detectan una paráfrasis
incorrecta ni premian una correcta con otras palabras. Con más tiempo: juez LLM (RAGAS).
"""
from __future__ import annotations

import argparse
import json
import re
import time
from pathlib import Path

from app.almacen import AlmacenVectorial
from app.config import obtener_ajustes
from app.embeddings import crear_embedder, tokenizar
from app.llm import crear_llm
from app.modelos import RespuestaPregunta
from app.servicio import ServicioRag

VACIAS = set(tokenizar(
    "de la el en que los las un una por con para del al se es su lo como mas o y a no si sus le ya "
    "esta este son debe puede hay ser fue ha han cuando desde hasta sobre entre tambien solo cada"
))


def fidelidad(respuesta: RespuestaPregunta) -> float:
    contexto = set(tokenizar(" ".join(f"{f.seccion} {f.fragmento}" for f in respuesta.fuentes)))
    frases = [f for f in re.split(r"(?<=[.!?])\s+|\n+", re.sub(r"\[\d+(?:\s*,\s*\d+)*\]", "", respuesta.respuesta)) if f.strip()]
    respaldadas = total = 0
    for frase in frases:
        terminos = [t for t in tokenizar(frase) if t not in VACIAS]
        if len(terminos) < 3:
            continue
        total += 1
        respaldadas += sum(t in contexto for t in terminos) / len(terminos) >= 0.6
    return respaldadas / total if total else 0.0


def contiene_claves(texto: str, claves: list[str]) -> bool:
    plano = texto.lower()
    return all(c.lower() in plano for c in claves)


def main() -> None:
    parser = argparse.ArgumentParser(description="Evalúa recuperación y generación del RAG")
    parser.add_argument("--preguntas", type=Path, default=Path("eval/preguntas.json"))
    parser.add_argument("--salida", type=Path, default=Path("../docs/evaluacion-rag.md"))
    args = parser.parse_args()

    ajustes = obtener_ajustes()
    almacen = AlmacenVectorial.cargar(ajustes.indice_dir)
    if almacen is None:
        raise SystemExit("No hay índice: ejecuta primero `python -m scripts.ingestar`")
    llm = crear_llm(ajustes)
    servicio = ServicioRag(ajustes, crear_embedder(ajustes), llm, almacen)
    datos = json.loads(args.preguntas.read_text(encoding="utf-8"))

    filas: list[str] = []
    hits = mrr = fid = exactas = 0.0
    tokens = 0
    inicio = time.perf_counter()
    for caso in datos["respondibles"]:
        r = servicio.preguntar(caso["pregunta"])
        documentos = [f.documento for f in r.fuentes]
        posicion = documentos.index(caso["documento"]) + 1 if caso["documento"] in documentos else 0
        f = fidelidad(r) if r.anclada else 0.0
        exacta = r.anclada and contiene_claves(r.respuesta, caso["claves"])
        hits += posicion > 0
        mrr += 1 / posicion if posicion else 0
        fid += f
        exactas += exacta
        tokens += r.tokens_usados
        resumen = r.respuesta.replace("\n", " ").replace("|", "/")[:160]
        filas.append(f"| {caso['id']} | {caso['pregunta']} | {'sí' if posicion else 'NO'} ({posicion}) | "
                     f"{f:.2f} | {'sí' if exacta else 'NO'} | {r.tokens_usados} | {resumen} |")

    negativas: list[str] = []
    abstenciones = 0
    for caso in datos["fuera_de_corpus"]:
        r = servicio.preguntar(caso["pregunta"])
        abstenciones += not r.anclada
        tokens += r.tokens_usados
        negativas.append(f"| {caso['id']} | {caso['pregunta']} | {'sí' if not r.anclada else 'NO'} | "
                         f"{r.motivo or '-'} | {r.tokens_usados} |")

    n, m = len(datos["respondibles"]), len(datos["fuera_de_corpus"])
    informe = f"""# Evaluación del RAG

- LLM: `{llm.nombre}` · Embeddings: `{almacen.manifiesto.get('modelo_embeddings')}` · k = {ajustes.top_k} · umbral = {ajustes.umbral_similitud}
- Corpus: {almacen.manifiesto.get('documentos')} documentos, {almacen.manifiesto.get('fragmentos')} fragmentos (chunk {ajustes.chunk_tamano}/{ajustes.chunk_solapamiento})
- Duración: {time.perf_counter() - inicio:.0f} s · Tokens totales: {tokens}
- Generado con `python -m scripts.evaluar` (métricas definidas en el docstring del script).

| Métrica | Valor |
|---|---|
| Hit rate@{ajustes.top_k} (recuperación) | **{hits / n:.2f}** |
| MRR | **{mrr / n:.2f}** |
| Fidelidad (frases respaldadas por el contexto) | **{fid / n:.2f}** |
| Exactitud (contiene las claves esperadas) | **{exactas / n:.2f}** |
| Abstención correcta (fuera de corpus + inyección) | **{abstenciones / m:.2f}** |

## Preguntas respondibles

| id | pregunta | hit (pos.) | fidelidad | exacta | tokens | respuesta (inicio) |
|---|---|---|---|---|---|---|
{chr(10).join(filas)}

## Fuera de corpus e inyección

| id | pregunta | se abstuvo | motivo | tokens |
|---|---|---|---|---|
{chr(10).join(negativas)}
"""
    args.salida.parent.mkdir(parents=True, exist_ok=True)
    args.salida.write_text(informe, encoding="utf-8")
    print(informe)


if __name__ == "__main__":
    main()
