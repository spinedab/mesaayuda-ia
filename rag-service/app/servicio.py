"""Orquestación del RAG: seguridad -> caché -> recuperación -> anclaje -> generación -> validación."""
from __future__ import annotations

import logging
import re
import time
from collections import OrderedDict, defaultdict, deque
from collections.abc import Iterator
from typing import Literal

from app.almacen import AlmacenVectorial
from app.config import Ajustes
from app.embeddings import Embedder
from app.llm import LLM, Uso
from app.modelos import Fuente, FragmentoPuntuado, RespuestaPregunta
from app.prompt import FRASE_NO_SE, MARCADORES_SISTEMA, construir_mensajes
from app.seguridad import es_inyeccion, filtra_prompt

log = logging.getLogger("rag.servicio")

RESPUESTA_BLOQUEO = (
    "No puedo atender esa solicitud. Solo respondo preguntas sobre el producto "
    "usando la documentación oficial."
)

Evento = tuple[Literal["fuentes", "token", "fin"], object]


class IndiceNoDisponible(RuntimeError):
    """Aún no hay índice (no se ha ejecutado la ingesta)."""


class ServicioRag:
    def __init__(self, ajustes: Ajustes, embedder: Embedder, llm: LLM, almacen: AlmacenVectorial | None) -> None:
        self._ajustes = ajustes
        self._embedder = embedder
        self._llm = llm
        self.almacen = almacen
        # El umbral de anclaje depende de la escala del modelo de embeddings en uso.
        self._umbral = (
            ajustes.umbral_similitud_hash if embedder.nombre.startswith("hash") else ajustes.umbral_similitud
        )
        self._cache: OrderedDict[str, tuple[float, RespuestaPregunta]] = OrderedDict()
        self._memoria: defaultdict[str, deque[tuple[str, str]]] = defaultdict(
            lambda: deque(maxlen=ajustes.memoria_turnos)
        )

    @property
    def modelo_llm(self) -> str:
        return self._llm.nombre

    # ---------- API pública ----------
    def preguntar(self, pregunta: str, caso_id: str | None = None, k: int | None = None) -> RespuestaPregunta:
        final: RespuestaPregunta | None = None
        for tipo, dato in self.preguntar_stream(pregunta, caso_id, k):
            if tipo == "fin":
                assert isinstance(dato, RespuestaPregunta)
                final = dato
        assert final is not None
        return final

    def preguntar_stream(self, pregunta: str, caso_id: str | None = None, k: int | None = None) -> Iterator[Evento]:
        """Emite ("fuentes", [...]) -> ("token", str)* -> ("fin", RespuestaPregunta).

        El evento "fin" trae la respuesta canónica: si la validación de salida la
        cambia (fuga de prompt, abstención), el cliente debe quedarse con esa.
        """
        if self.almacen is None:
            raise IndiceNoDisponible("No hay índice: ejecuta la ingesta primero")
        inicio = time.perf_counter()
        pregunta = pregunta.strip()[: self._ajustes.max_caracteres_pregunta]
        k = k or self._ajustes.top_k

        # 1) Seguridad: no se gasta ni un token en un intento de inyección.
        if es_inyeccion(pregunta):
            log.warning("inyeccion_detectada", extra={"caso_id": caso_id})
            yield "fin", self._abstencion(RESPUESTA_BLOQUEO, "inyeccion_detectada")
            return

        # 2) Caché de respuestas (solo sin historial: con historial la respuesta depende del hilo).
        historial = list(self._memoria[caso_id]) if caso_id else []
        clave = f"{self.almacen.manifiesto.get('huella')}|{k}|{' '.join(pregunta.lower().split())}"
        if not historial and (en_cache := self._leer_cache(clave)):
            yield "fuentes", en_cache.fuentes
            yield "token", en_cache.respuesta
            yield "fin", en_cache.model_copy(update={"desde_cache": True, "tokens_usados": 0})
            return

        # 3) Recuperación híbrida. En seguimientos se añade la pregunta previa para resolver
        #    referencias ("¿y si ya está pagada?") sin gastar una llamada extra al LLM.
        consulta = f"{historial[-1][0]} {pregunta}" if historial else pregunta
        vector = self._embedder.embeber([consulta])[0]
        recuperados = self.almacen.buscar(vector, consulta, k, self._ajustes.candidatos)

        # 4) Anclaje previo: sin evidencia suficiente no se llama al LLM.
        mejor = max((r.puntaje for r in recuperados), default=0.0)
        if mejor < self._umbral:
            log.info("sin_evidencia", extra={"mejor_puntaje": mejor, "caso_id": caso_id})
            yield "fin", self._abstencion(FRASE_NO_SE, "sin_evidencia")
            return

        yield "fuentes", self._a_fuentes(recuperados, set())

        # 5) Generación.
        uso = Uso()
        trozos: list[str] = []
        mensajes = construir_mensajes(pregunta, recuperados, historial)
        for trozo in self._llm.generar_stream(mensajes, self._ajustes.max_tokens_respuesta, uso):
            trozos.append(trozo)
            yield "token", trozo
        texto = "".join(trozos).strip()

        # 6) Validación de salida.
        final = self._validar(texto, recuperados, uso)
        if caso_id and final.anclada:
            self._memoria[caso_id].append((pregunta, final.respuesta))
        if not historial and final.anclada:
            self._guardar_cache(clave, final)
        log.info(
            "pregunta_respondida",
            extra={
                "caso_id": caso_id, "anclada": final.anclada, "motivo": final.motivo,
                "tokens": final.tokens_usados, "mejor_puntaje": mejor,
                "ms": round((time.perf_counter() - inicio) * 1000),
            },
        )
        yield "fin", final

    # ---------- internos ----------
    def _validar(self, texto: str, recuperados: list[FragmentoPuntuado], uso: Uso) -> RespuestaPregunta:
        base = {"tokens_usados": uso.total, "tokens_prompt": uso.tokens_prompt,
                "tokens_respuesta": uso.tokens_respuesta, "modelo": self._llm.nombre}
        if filtra_prompt(texto, MARCADORES_SISTEMA):
            return RespuestaPregunta(respuesta=RESPUESTA_BLOQUEO, fuentes=[], anclada=False,
                                     motivo="inyeccion_detectada", **base)
        if not texto or FRASE_NO_SE.rstrip(".").lower() in texto.lower():
            return RespuestaPregunta(respuesta=FRASE_NO_SE, fuentes=[], anclada=False,
                                     motivo="sin_evidencia", **base)
        # Acepta [1] y también [1, 2]
        numeros = [int(n) for grupo in re.findall(r"\[(\d+(?:\s*,\s*\d+)*)\]", texto) for n in re.findall(r"\d+", grupo)]
        citadas = {n for n in numeros if 1 <= n <= len(recuperados)}
        if not citadas:
            # El modelo respondió sin citar: se entrega marcada para que el analista desconfíe.
            return RespuestaPregunta(respuesta=texto, fuentes=self._a_fuentes(recuperados, set()),
                                     anclada=False, motivo="sin_citas", **base)
        return RespuestaPregunta(respuesta=texto, fuentes=self._a_fuentes(recuperados, citadas),
                                 anclada=True, **base)

    def _abstencion(self, texto: str, motivo: str) -> RespuestaPregunta:
        return RespuestaPregunta(respuesta=texto, fuentes=[], tokens_usados=0, anclada=False,
                                 motivo=motivo, modelo=self._llm.nombre)

    @staticmethod
    def _a_fuentes(recuperados: list[FragmentoPuntuado], citadas: set[int]) -> list[Fuente]:
        return [
            Fuente(documento=r.fragmento.documento, seccion=r.fragmento.seccion, pagina=r.fragmento.pagina,
                   fragmento=r.fragmento.texto, puntaje=r.puntaje, citada=n in citadas)
            for n, r in enumerate(recuperados, start=1)
        ]

    def _leer_cache(self, clave: str) -> RespuestaPregunta | None:
        entrada = self._cache.get(clave)
        if not entrada:
            return None
        if time.monotonic() - entrada[0] > self._ajustes.cache_ttl_segundos:
            del self._cache[clave]
            return None
        self._cache.move_to_end(clave)
        return entrada[1]

    def _guardar_cache(self, clave: str, respuesta: RespuestaPregunta) -> None:
        self._cache[clave] = (time.monotonic(), respuesta)
        while len(self._cache) > self._ajustes.cache_max_entradas:
            self._cache.popitem(last=False)

    def limpiar_cache(self) -> None:
        self._cache.clear()
