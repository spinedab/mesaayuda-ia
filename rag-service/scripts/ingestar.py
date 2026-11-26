"""CLI de ingesta:  python -m scripts.ingestar [--forzar]"""
from __future__ import annotations

import argparse

from app.config import obtener_ajustes
from app.embeddings import crear_embedder
from app.ingesta.pipeline import ingestar


def main() -> None:
    parser = argparse.ArgumentParser(description="Indexa el corpus de manuales")
    parser.add_argument("--forzar", action="store_true", help="reindexa aunque el corpus no haya cambiado")
    args = parser.parse_args()
    ajustes = obtener_ajustes()
    _, resultado = ingestar(ajustes, crear_embedder(ajustes), forzar=args.forzar)
    print(resultado.model_dump_json(indent=2))


if __name__ == "__main__":
    main()
