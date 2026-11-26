"""Contratos de entrada/salida (Pydantic) y tipos de dominio del RAG."""
from __future__ import annotations

from dataclasses import asdict, dataclass

from pydantic import BaseModel, Field


@dataclass(frozen=True)
class Fragmento:
    """Unidad indexada: un trozo de documento con metadatos para poder citarlo."""

    id: str
    documento: str
    seccion: str
    pagina: int | None
    texto: str

    def a_dict(self) -> dict[str, object]:
        return asdict(self)


@dataclass(frozen=True)
class FragmentoPuntuado:
    fragmento: Fragmento
    puntaje: float  # similitud coseno pregunta-fragmento (0..1), interpretable
    puntaje_fusion: float  # RRF de la búsqueda híbrida, usado solo para ordenar


class PeticionPregunta(BaseModel):
    pregunta: str = Field(min_length=3, max_length=4000, examples=["¿Cómo anulo una factura ya validada?"])
    caso_id: str | None = Field(default=None, description="Activa la memoria conversacional de ese caso")
    k: int | None = Field(default=None, ge=1, le=10, description="Fragmentos a recuperar (por defecto 4)")


class Fuente(BaseModel):
    documento: str
    seccion: str
    pagina: int | None = None
    fragmento: str
    puntaje: float
    citada: bool = Field(description="True si la respuesta cita explícitamente esta fuente como [n]")


class RespuestaPregunta(BaseModel):
    respuesta: str
    fuentes: list[Fuente]
    tokens_usados: int
    tokens_prompt: int = 0
    tokens_respuesta: int = 0
    anclada: bool = Field(description="False cuando el asistente se abstuvo (sin evidencia o bloqueo)")
    motivo: str | None = Field(default=None, description="sin_evidencia | inyeccion_detectada | sin_citas")
    desde_cache: bool = False
    modelo: str = ""


class PeticionIngesta(BaseModel):
    forzar: bool = Field(default=False, description="Reindexa aunque el corpus no haya cambiado")


class ResultadoIngesta(BaseModel):
    documentos: int
    fragmentos: int
    modelo_embeddings: str
    dimension: int
    omitida: bool = Field(description="True si el corpus no cambió y se reutilizó el índice")
    segundos: float
