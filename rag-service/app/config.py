"""Configuración del servicio. Todo llega por variables de entorno con prefijo RAG_."""
from __future__ import annotations

from functools import lru_cache
from pathlib import Path
from typing import Literal

from pydantic_settings import BaseSettings, SettingsConfigDict


class Ajustes(BaseSettings):
    model_config = SettingsConfigDict(env_file=".env", env_prefix="RAG_", extra="ignore")

    # Rutas
    corpus_dir: Path = Path("../corpus")
    indice_dir: Path = Path("./data/indice")

    # Proveedores (interfaz + adaptadores; "hash"/"mock" funcionan sin modelos ni red)
    # "auto" usa Ollama si responde y tiene el modelo; si no, cae al adaptador sin modelos.
    # Así la solución levanta en cualquier máquina y mejora sola cuando hay Ollama.
    proveedor_embeddings: Literal["auto", "ollama", "hash"] = "auto"
    proveedor_llm: Literal["auto", "ollama", "mock"] = "auto"
    ollama_url: str = "http://localhost:11434"
    modelo_embeddings: str = "bge-m3"
    modelo_llm: str = "gemma4:e4b"
    timeout_llm_segundos: float = 120.0

    # Chunking (ver docs/adr/0003-estrategia-de-chunking.md)
    chunk_tamano: int = 900
    chunk_solapamiento: int = 150

    # Recuperación
    top_k: int = 4
    candidatos: int = 12
    umbral_similitud: float = 0.38  # calibrado con scripts/evaluar.py para bge-m3
    # Los embeddings por hashing puntúan en otra escala (respondibles >= 0,27; fuera de corpus <= 0,21).
    umbral_similitud_hash: float = 0.24

    # Control de costos
    max_tokens_respuesta: int = 400
    max_caracteres_pregunta: int = 1000
    cache_ttl_segundos: int = 3600
    cache_max_entradas: int = 256

    # Memoria conversacional por caso
    memoria_turnos: int = 3

    # Secreto compartido con la API .NET (única puerta de entrada). Vacío = sin control (solo dev).
    api_key: str = ""

    # Ingesta automática al arrancar si no existe índice
    ingesta_al_iniciar: bool = True


@lru_cache
def obtener_ajustes() -> Ajustes:
    return Ajustes()
