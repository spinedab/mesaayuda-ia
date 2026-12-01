"""API HTTP del servicio RAG (FastAPI)."""
from __future__ import annotations

import contextvars
import json
import logging
import secrets
import sys
import uuid
from collections.abc import AsyncIterator, Awaitable, Callable, Iterator
from contextlib import asynccontextmanager
from datetime import UTC, datetime

from fastapi import Depends, FastAPI, Header, HTTPException, Request, Response
from fastapi.responses import StreamingResponse

from app.almacen import AlmacenVectorial
from app.config import Ajustes, obtener_ajustes
from app.embeddings import crear_embedder
from app.ingesta.pipeline import ingestar
from app.llm import ErrorLLM, crear_llm
from app.modelos import PeticionIngesta, PeticionPregunta, RespuestaPregunta, ResultadoIngesta
from app.servicio import IndiceNoDisponible, ServicioRag

correlacion: contextvars.ContextVar[str] = contextvars.ContextVar("correlacion", default="-")
_RESERVADOS = set(logging.LogRecord("", 0, "", 0, "", (), None).__dict__) | {"message", "asctime"}


class FormatoJson(logging.Formatter):
    """Logging estructurado: una línea JSON por evento, con el id de correlación de la API .NET."""

    def format(self, record: logging.LogRecord) -> str:
        datos: dict[str, object] = {
            "ts": datetime.now(UTC).isoformat(timespec="milliseconds"),
            "nivel": record.levelname,
            "logger": record.name,
            "evento": record.getMessage(),
            "correlacion": correlacion.get(),
        }
        datos.update({k: v for k, v in record.__dict__.items() if k not in _RESERVADOS})
        if record.exc_info:
            datos["excepcion"] = self.formatException(record.exc_info)
        return json.dumps(datos, ensure_ascii=False, default=str)


def configurar_logging() -> None:
    manejador = logging.StreamHandler(sys.stdout)
    manejador.setFormatter(FormatoJson())
    logging.basicConfig(level=logging.INFO, handlers=[manejador], force=True)
    logging.getLogger("httpx").setLevel(logging.WARNING)


log = logging.getLogger("rag.api")


def crear_app(ajustes: Ajustes | None = None, servicio: ServicioRag | None = None) -> FastAPI:
    ajustes = ajustes or obtener_ajustes()

    @asynccontextmanager
    async def ciclo_de_vida(app: FastAPI) -> AsyncIterator[None]:
        configurar_logging()
        if servicio is not None:  # inyectado en pruebas
            app.state.servicio = servicio
            app.state.embedder = None
            yield
            return
        embedder = crear_embedder(ajustes)
        almacen = AlmacenVectorial.cargar(ajustes.indice_dir)
        if ajustes.ingesta_al_iniciar:
            try:
                almacen, resultado = ingestar(ajustes, embedder)
                log.info("ingesta_inicial", extra=resultado.model_dump())
            except Exception:  # el servicio arranca igual; /health informa que falta el índice
                log.exception("ingesta_inicial_fallida")
        llm = crear_llm(ajustes)
        log.info("proveedores", extra={"embeddings": embedder.nombre, "llm": llm.nombre})
        app.state.embedder = embedder
        app.state.servicio = ServicioRag(ajustes, embedder, llm, almacen)
        yield

    app = FastAPI(
        title="MesaAyuda IA – Servicio RAG",
        version="0.1.0",
        description="Ingesta de manuales, búsqueda híbrida (vectorial + BM25) y respuestas ancladas con citas.",
        lifespan=ciclo_de_vida,
    )

    @app.middleware("http")
    async def con_correlacion(request: Request, call_next: Callable[[Request], Awaitable[Response]]) -> Response:
        identificador = request.headers.get("X-Correlation-Id") or uuid.uuid4().hex
        correlacion.set(identificador)
        respuesta = await call_next(request)
        respuesta.headers["X-Correlation-Id"] = identificador
        return respuesta

    def exigir_api_key(x_api_key: str = Header(default="")) -> None:
        if ajustes.api_key and not secrets.compare_digest(x_api_key, ajustes.api_key):
            raise HTTPException(status_code=401, detail="API key inválida")

    def obtener_servicio(request: Request) -> ServicioRag:
        servicio_actual: ServicioRag = request.app.state.servicio
        # Auto-recuperación: si la ingesta inicial falló (p. ej. Ollama aún descargando el modelo),
        # se reintenta en la primera petición en lugar de exigir un reinicio.
        if servicio_actual.almacen is None and request.app.state.embedder is not None:
            try:
                servicio_actual.almacen, resultado = ingestar(ajustes, request.app.state.embedder)
                log.info("ingesta_diferida", extra=resultado.model_dump())
            except Exception:
                log.exception("ingesta_diferida_fallida")
        return servicio_actual

    @app.get("/health", tags=["operación"])
    def health(servicio: ServicioRag = Depends(obtener_servicio)) -> dict[str, object]:
        almacen = servicio.almacen
        return {
            "estado": "ok" if almacen else "sin_indice",
            "fragmentos": len(almacen.fragmentos) if almacen else 0,
            # Proveedores realmente en uso (con "auto" pueden ser Ollama o los adaptadores sin modelos).
            "modelo_embeddings": str(almacen.manifiesto.get("modelo_embeddings")) if almacen else "-",
            "modelo_llm": servicio.modelo_llm,
        }

    @app.post("/ingesta", response_model=ResultadoIngesta, tags=["rag"], dependencies=[Depends(exigir_api_key)])
    def ingesta(peticion: PeticionIngesta, request: Request) -> ResultadoIngesta:
        """Lee el corpus (PDF y Markdown), lo fragmenta, calcula embeddings y persiste el índice."""
        embedder = request.app.state.embedder or crear_embedder(ajustes)
        almacen, resultado = ingestar(ajustes, embedder, forzar=peticion.forzar)
        servicio: ServicioRag = request.app.state.servicio
        servicio.almacen = almacen
        servicio.limpiar_cache()
        log.info("ingesta", extra=resultado.model_dump())
        return resultado

    @app.post("/preguntar", response_model=RespuestaPregunta, tags=["rag"], dependencies=[Depends(exigir_api_key)])
    def preguntar(peticion: PeticionPregunta, servicio: ServicioRag = Depends(obtener_servicio)) -> RespuestaPregunta:
        """Responde usando solo el corpus. Si no hay evidencia, se abstiene (`anclada=false`)."""
        try:
            return servicio.preguntar(peticion.pregunta, peticion.caso_id, peticion.k)
        except IndiceNoDisponible as error:
            raise HTTPException(status_code=503, detail=str(error)) from error
        except ErrorLLM as error:
            raise HTTPException(status_code=503, detail=str(error)) from error

    @app.post("/preguntar/stream", tags=["rag"], dependencies=[Depends(exigir_api_key)])
    def preguntar_stream(
        peticion: PeticionPregunta, servicio: ServicioRag = Depends(obtener_servicio)
    ) -> StreamingResponse:
        """Igual que /preguntar pero en Server-Sent Events: `fuentes`, `token`*, `fin` (o `error`)."""

        def eventos() -> Iterator[str]:
            try:
                for tipo, dato in servicio.preguntar_stream(peticion.pregunta, peticion.caso_id, peticion.k):
                    if tipo == "token":
                        cuerpo = json.dumps({"texto": dato}, ensure_ascii=False)
                    elif tipo == "fuentes":
                        cuerpo = json.dumps([f.model_dump() for f in dato], ensure_ascii=False)  # type: ignore[attr-defined]
                    else:
                        cuerpo = dato.model_dump_json()  # type: ignore[attr-defined]
                    yield f"event: {tipo}\ndata: {cuerpo}\n\n"
            except (IndiceNoDisponible, ErrorLLM) as error:
                yield f"event: error\ndata: {json.dumps({'detalle': str(error)}, ensure_ascii=False)}\n\n"

        return StreamingResponse(
            eventos(), media_type="text/event-stream",
            headers={"Cache-Control": "no-cache", "X-Accel-Buffering": "no"},
        )

    return app


app = crear_app()
