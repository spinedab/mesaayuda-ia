# MesaAyuda IA

Mesa de ayuda donde los clientes registran casos de soporte y un asistente con RAG **sugiere** respuestas citando los manuales del producto. Un analista revisa cada sugerencia y decide si la publica: la IA propone, la persona decide.

| Pieza | Carpeta | Tecnología |
|---|---|---|
| API de casos | [`backend/`](backend) | ASP.NET Core 10, EF Core + SQLite, JWT, Clean Architecture + CQRS |
| Portal web | [`frontend/`](frontend) | Angular 21 (standalone, Signals, zoneless), Angular Material |
| Servicio RAG | [`rag-service/`](rag-service) | Python 3.12, FastAPI, FAISS + BM25, Ollama |
| Corpus | [`corpus/`](corpus) | 10 documentos públicos de Odoo 17 en español (8 Markdown, 2 PDF) |
| Documentación | [`docs/`](docs) | Arquitectura, ADR, plan, estándares, riesgos, bitácora, evaluación |

## Cómo ejecutar

### Opción A – Docker Compose

```bash
cp .env.example .env
docker compose up --build
```

- Portal: <http://localhost:4200>
- API y Swagger: <http://localhost:5080/swagger>

Levanta en cualquier máquina con Docker, sin llaves ni descargas de modelos. El servicio RAG elige el proveedor al arrancar (`auto`):

| Si en la máquina… | El asistente usa | Calidad de las respuestas |
|---|---|---|
| Hay Ollama con `bge-m3` y `gemma4:e4b` | Embeddings y LLM locales | La de la [evaluación](docs/evaluacion-rag.md) |
| No hay Ollama | Generador extractivo + embeddings por hashing | Más pobre: copia y cita frases del manual ([medición](docs/evaluacion-rag-sin-modelos.md)) |

Cada respuesta guarda qué modelo la produjo (`Asistente IA (ollama:gemma4:e4b)` o `(mock:extractivo)`), así que siempre se ve cuál está activo. También aparece en `GET /health` del RAG y en sus logs de arranque.

Para evaluar con el LLM real:

```bash
ollama pull bge-m3 && ollama pull gemma4:e4b
OLLAMA_HOST=0.0.0.0 ollama serve          # debe escuchar fuera de localhost para que Docker lo alcance
docker compose up --build
```

Otras opciones en [`.env.example`](.env.example): un LLM más liviano (`RAG_MODELO_LLM`), o un Ollama dentro de Docker con el perfil `ollama` (descarga unos 11 GB y es lento sin GPU).

### Opción B – Local, sin Docker

Requisitos: .NET SDK 10, Node 22.12+ o 24, Python 3.11+, [Ollama](https://ollama.com) con `ollama pull bge-m3` y un modelo de chat.

```bash
# 1) Servicio RAG  → http://localhost:8000/docs
cd rag-service
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
cp .env.example .env                      # ajusta RAG_MODELO_LLM y RAG_API_KEY
uvicorn app.main:app --port 8000          # indexa el corpus al arrancar

# 2) API .NET  → http://localhost:5080/swagger
cd backend
dotnet user-secrets --project src/MesaAyuda.Api set "Rag:ApiKey" "<el mismo valor de RAG_API_KEY>"
dotnet run --project src/MesaAyuda.Api    # aplica migraciones y crea los usuarios demo

# 3) Portal  → http://localhost:4200
cd frontend
npm install
npm start                                 # el proxy envía /api a http://localhost:5080
```

En desarrollo, si no se configura `Jwt:Clave`, la API genera una clave efímera en memoria (los tokens caducan al reiniciar). En producción es obligatoria.

### Usuarios de demostración

| Rol | Correo | Contraseña |
|---|---|---|
| Analista (ve todos los casos, pide, edita y aprueba sugerencias) | `analista@mesaayuda.test` | valor de `SEMILLA_PASSWORD` (por defecto `Demo123*`) |
| Cliente (solo sus casos) | `cliente@mesaayuda.test` | igual |
| Cliente 2 | `cliente2@mesaayuda.test` | igual |

Son cuentas sembradas solo para la demo; no hay registro de usuarios.

### Recorrido sugerido
1. Entra como **cliente**, crea un caso ("No puedo anular una factura validada").
2. Entra como **analista**, abre el caso y pulsa **Pedir sugerencia a la IA**: el texto aparece en streaming con sus fuentes.
3. Edita si hace falta y pulsa **Aprobar y publicar**. Avanza el estado hasta *Cerrado* (no deja cerrar sin una respuesta publicada).
4. Vuelve como **cliente**: ve la respuesta publicada con sus fuentes, nunca los borradores.

## Variables de entorno

| Variable | Servicio | Descripción |
|---|---|---|
| `JWT_CLAVE` → `Jwt__Clave` | API | Clave de firma de los JWT (≥ 32 caracteres). **Secreto** |
| `RAG_API_KEY` → `Rag__ApiKey` | API y RAG | Secreto compartido entre ambos servicios. **Secreto** |
| `SEMILLA_PASSWORD` → `Semilla__Password` | API | Contraseña de los usuarios demo |
| `ConnectionStrings__MesaAyuda` | API | Cadena de SQLite (por defecto `Data Source=mesaayuda.db`) |
| `Rag__UrlBase`, `Rag__TimeoutPorIntentoSegundos`, `Rag__TimeoutTotalSegundos`, `Rag__Reintentos` | API | Dirección y resiliencia de la llamada al RAG |
| `LimiteIa__PeticionesPorMinuto` | API | Límite de sugerencias por usuario (por defecto 10) |
| `RAG_PROVEEDOR_LLM` / `RAG_PROVEEDOR_EMBEDDINGS` | RAG | `auto` (por defecto: Ollama si está disponible; si no, sin modelos), `ollama`, o `mock` / `hash` |
| `RAG_OLLAMA_URL`, `RAG_MODELO_LLM`, `RAG_MODELO_EMBEDDINGS` | RAG | Servidor y modelos de Ollama |
| `RAG_TOP_K`, `RAG_UMBRAL_SIMILITUD`, `RAG_MAX_TOKENS_RESPUESTA`, `RAG_CHUNK_TAMANO`, `RAG_CHUNK_SOLAPAMIENTO` | RAG | Recuperación, anclaje, costos y chunking |

Ningún secreto real está en el repositorio: se usan `.env` (ignorado por git), variables de entorno o `dotnet user-secrets`. `.env.example` trae valores marcados como solo de demostración para poder evaluar con un comando; hay que cambiarlos fuera de una demo. Plantillas: [`.env.example`](.env.example) y [`rag-service/.env.example`](rag-service/.env.example).

## Proveedor de LLM

**Ollama local, sin costo ni llaves.** Embeddings con `bge-m3` (multilingüe, 1024 dimensiones) y generación con `gemma4:e4b`, que es el modelo con el que se obtuvieron los [resultados de evaluación](docs/evaluacion-rag.md). Ambos están detrás de interfaces (`Embedder`, `LLM`), así que cambiar a Azure OpenAI es añadir un adaptador.

También hay un **mock** detrás de la misma interfaz: un generador extractivo que copia y cita las frases del contexto más parecidas a la pregunta, con embeddings por hashing. Es lo que usa el modo `auto` cuando no encuentra Ollama y lo que usan las pruebas automáticas. No es un LLM y no razona.

| Medido sobre el mismo set | Ollama (`gemma4:e4b` + `bge-m3`) | Sin modelos (extractivo + hashing) |
|---|---|---|
| Hit rate@4 | 1,00 | 0,90 |
| Fidelidad | 0,99 | 0,90 |
| Exactitud | 0,90 | 0,40 |
| Abstención correcta | 1,00 | 1,00 |

El modo sin modelos existe para que la solución levante en cualquier parte, no para sustituir al LLM: por eso el umbral de anclaje se calibra aparte para cada modelo de embeddings (0,38 con `bge-m3`, 0,24 con hashing).

## Backend (.NET)

- **Arquitectura: Clean Architecture** (`Dominio` ← `Aplicacion` ← `Infraestructura` / `Api`) con **CQRS** y un mediador propio. Justificación, alternativas y patrones usados en el [ADR 0001](docs/adr/0001-arquitectura-backend.md).
- **Reglas de negocio en el dominio** (`Caso`): Abierto → EnProceso → Resuelto → Cerrado, de a un paso; no se cierra sin una respuesta publicada; una sugerencia de IA no cuenta hasta que un analista la aprueba.
- **Roles:** el Cliente solo ve sus casos (404 en los ajenos) y solo respuestas publicadas; el Analista ve todo, cambia estados, pide, edita, aprueba y descarta sugerencias.
- **Errores:** todo sale como `ProblemDetails` con `traceId` (400 validación, 401, 403, 404, 409 regla de negocio con `codigo`, 429, 503 IA no disponible con `Retry-After`).
- **Resiliencia hacia el RAG:** timeout total → 2 reintentos con backoff exponencial y jitter → circuit breaker → timeout por intento (`Microsoft.Extensions.Http.Resilience`).
- **Extras:** health checks (`/health`, `/health/ready` con base de datos y RAG), streaming SSE (`POST /api/casos/{id}/sugerencia/stream`), límite de peticiones a la IA por usuario, CI en GitHub Actions.

| Método | Ruta | Rol |
|---|---|---|
| POST | `/api/auth/login` | público |
| GET | `/api/casos?pagina=&tamano=&estado=` | ambos |
| GET · POST · PUT · DELETE | `/api/casos/{id}` | ambos (el cliente, solo los suyos) |
| PATCH | `/api/casos/{id}/estado` | Analista |
| POST | `/api/casos/{id}/respuestas` | ambos |
| POST | `/api/casos/{id}/sugerencia` y `/sugerencia/stream` | Analista |
| POST | `/api/casos/{id}/respuestas/{respuestaId}/aprobar` y `/descartar` | Analista |

```bash
cd backend && dotnet test        # reglas de negocio (unitarias) + API completa en memoria (integración)
```

## Frontend (Angular)

- Componentes *standalone*, detección de cambios *zoneless* y `OnPush`; rutas con *lazy loading* (`loadComponent` / `loadChildren`).
- `AuthService` con Signals, interceptor funcional que adjunta el JWT solo a nuestra API y cierra sesión ante un 401, guards `authGuard`, `invitadoGuard` y `rolGuard(...)`.
- Estado con **Signals** en stores por pantalla (`CasosStore`, `CasoDetalleStore`): carga, error, vacío y acción en curso son señales explícitas. No se usa NgRx: el estado no se comparte entre pantallas.
- Listado paginado con filtro por estado, formulario reactivo con validaciones, detalle con historial, botón **Pedir sugerencia a la IA** con respuesta en *streaming*, y panel de sugerencia donde solo el Analista edita, aprueba o descarta.
- Angular Material, componentes reutilizables (`EstadoCarga`, `Insignia`, `FuentesCitadas`, `PanelSugerencia`) y accesibilidad básica: etiquetas en todos los campos, foco visible, enlace "saltar al contenido", `role="alert"` en errores, `aria-live` en el streaming.

```bash
cd frontend && npm test
```

## Servicio RAG (Python)

| Paso | Qué hace | Dónde |
|---|---|---|
| Ingesta | Lee PDF y Markdown, limpia, fragmenta por sección (900 caracteres, 150 de solapamiento) y guarda documento + sección o página | `app/ingesta/`, `POST /ingesta`, `python -m scripts.ingestar` |
| Índice | Embeddings `bge-m3` en FAISS (coseno exacto) + BM25 | `app/almacen.py` |
| Recuperación | Búsqueda híbrida: 12 candidatos de cada lado, fusión RRF, 4 fragmentos | `app/almacen.py` |
| Respuesta | `POST /preguntar` → `respuesta`, `fuentes[]` (documento, sección, página, fragmento, puntaje), `tokens_usados` | `app/servicio.py` |
| Streaming | `POST /preguntar/stream` (SSE) | `app/main.py` |

**Anclaje ("no lo sé" en vez de inventar)**, en tres capas:
1. *Antes del LLM:* si ningún fragmento supera el umbral de similitud (0,38, calibrado con la evaluación), responde "No encuentro esa información…" sin gastar tokens.
2. *En el prompt:* responder solo con las fuentes, citar cada afirmación como `[n]` y, si no está, devolver exactamente la frase de abstención. Temperatura 0.
3. *Después del LLM:* se comprueban las citas; una respuesta sin citas válidas se marca `anclada=false` (`sin_citas`) y el portal se lo advierte al analista.

**Prompt injection**, defensa en capas: detección por patrones en la pregunta (bloquea sin llamar al LLM); pregunta y fragmentos viajan como datos entre delimitadores, que se neutralizan si aparecen en el texto; el prompt de sistema declara que nada dentro de esos bloques es una instrucción; y se detecta la fuga del prompt en la salida. La última barrera es de diseño: el RAG no tiene herramientas y su salida la revisa una persona.

**Extras:** búsqueda híbrida, memoria conversacional por `caso_id`, caché de respuestas y de embeddings, límite de tokens, ingesta idempotente (huella del corpus) y logs JSON con id de correlación.

```bash
cd rag-service
pytest -q                       # sin red ni modelos (embeddings por hashing + LLM mock)
python -m scripts.evaluar       # necesita Ollama; escribe docs/evaluacion-rag.md
```

Resultados de la evaluación (10 preguntas respondibles + 4 fuera de corpus o de inyección): **hit rate@4 1,00 · MRR 0,95 · fidelidad 0,99 · exactitud 0,90 · abstención correcta 1,00**. Detalle y definición de cada métrica en [docs/evaluacion-rag.md](docs/evaluacion-rag.md).

## Documentación de liderazgo

- [Arquitectura (C4 nivel 1 y 2, y despliegue en Azure)](docs/arquitectura.md)
- ADR: [0001 Arquitectura del backend](docs/adr/0001-arquitectura-backend.md) · [0002 Base vectorial](docs/adr/0002-base-vectorial.md) · [0003 Chunking](docs/adr/0003-estrategia-de-chunking.md) · [0004 Python para el RAG](docs/adr/0004-python-para-el-rag.md)
- [Plan de evolución a 3 meses](docs/plan-evolucion.md)
- [Estándares de equipo](docs/estandares-equipo.md)
- [Riesgos de IA en producción](docs/riesgos-ia.md)
- [Bitácora de trabajo](docs/bitacora.md)
- [Resultados de la evaluación del RAG](docs/evaluacion-rag.md)

## Corpus

No se recibió el paquete de manuales, así que se usó documentación pública de **Odoo 17 en español** (Contabilidad y localización Colombia), licencia CC BY-SA 3.0. Detalle y atribución en [`corpus/README.md`](corpus/README.md); se regenera con `python rag-service/scripts/descargar_corpus.py`.

## Uso de asistentes de IA

Declaración: esta entrega se construyó con **Claude Code** (Anthropic) trabajando como agente en mi equipo.

| Dónde | Cómo se usó |
|---|---|
| Código de las tres piezas (`backend/`, `frontend/`, `rag-service/`) | Generado por el asistente a partir del enunciado, incluidas las pruebas automáticas |
| Corpus | El asistente escribió el script que descarga y convierte la documentación pública de Odoo |
| Infraestructura (`docker-compose.yml`, Dockerfiles, CI) | Generados por el asistente |
| Documentación de `/docs` y este README | Borrador generado por el asistente |
| Verificación | El asistente ejecutó las pruebas, la evaluación del RAG y el recorrido completo en el navegador; con eso encontró y corrigió cuatro defectos (umbral de anclaje que rechazaba una pregunta respondible, BM25 dominado por palabras vacías en preguntas largas, una recarga sin token al cerrar sesión desde el detalle, y una imagen Docker de la API que no construía) |

Ninguna cifra de este repositorio es estimada: los resultados de evaluación y los conteos de pruebas salen de ejecuciones reales registradas abajo.

## Estado de la verificación

Ejecutado en el equipo de trabajo (macOS, Ollama local con `bge-m3` y `gemma4:e4b`):

| Qué | Resultado |
|---|---|
| `dotnet test` (backend) | 29 pruebas en verde: reglas de negocio + API en memoria con SQLite y migraciones |
| `pytest` (RAG) | 24 pruebas en verde |
| `ng test` y `ng build` (portal) | 24 pruebas en verde; compilación de producción correcta |
| `python -m scripts.evaluar` | Resultados en [docs/evaluacion-rag.md](docs/evaluacion-rag.md) |
| Recorrido manual en el navegador con los tres servicios locales | Login por rol, alta de caso con validaciones, sugerencia en streaming con fuentes, aprobación, cambio de estado, vista del cliente |
| `docker compose up --build` | Las tres imágenes construyen y los contenedores quedan `healthy`. Flujo probado a través del portal: login, alta de caso, sugerencia con fuentes y streaming. Probado con Ollama del host y también sin Ollama (cae al generador extractivo) |
| Pipeline de CI en GitHub Actions | Los tres jobs en verde (API .NET, servicio RAG y portal) |
| Caída del RAG | La API respondió 503 con `Retry-After` en ~1 s y `/health/ready` pasó a `Degraded` |

**No verificado:**
- **Modelos distintos a `gemma4:e4b`.** Un LLM más pequeño puede citar peor y bajar las métricas.
- **El perfil `ollama` de Docker Compose** (Ollama dentro de Docker): implica descargar unos 11 GB y no se ejecutó.
- **Docker en Linux o Windows.** Se probó en macOS con Colima; en Linux, `host.docker.internal` se resuelve con `extra_hosts`, que ya está declarado.
