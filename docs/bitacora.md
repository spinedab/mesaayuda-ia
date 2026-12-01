# Bitácora de trabajo

La hora exacta de cada paso está en el historial de commits (`git log --date=iso`). Aquí queda el razonamiento: qué se priorizó, qué se recortó y por qué.

## Orden de trabajo y por qué

| Orden | Bloque | Decisión |
|---|---|---|
| 1 | Lectura, estructura del repositorio y corpus | No llegó el paquete de manuales: se usó documentación pública de Odoo 17 en español (10 documentos, 8 Markdown y 2 PDF) con un script que la descarga de forma reproducible |
| 2 | **Servicio RAG** | Se adelantó a la API (el enunciado sugiere el orden inverso) porque es la pieza con más incertidumbre y de la que dependen el contrato de la API y el panel de fuentes del portal |
| 3 | Evaluación del RAG | Antes de seguir: el umbral de anclaje inicial (0,45) rechazaba una pregunta respondible; con la evaluación se calibró a 0,38 y se corrigió el reconocimiento de citas múltiples `[1, 2]` |
| 4 | **API .NET** | Dominio y pruebas de reglas primero; después casos de uso, persistencia, JWT y el cliente resiliente del RAG |
| 5 | **Portal Angular** | Se escribió contra el contrato ya fijado por la API: login, listado, alta, detalle y panel de sugerencia con streaming |
| 6 | Documentación de liderazgo, compose y CI | Se fue escribiendo en los tiempos muertos de descargas y compilaciones |

## Defectos encontrados al verificar (y corregidos)
- **RAG – umbral de anclaje:** con 0,45 se abstenía ante "¿Qué es el CUFE?", que sí está en el corpus. Lo detectó la evaluación.
- **RAG – BM25 con palabras vacías:** con la pregunta larga de un caso real (título + descripción) el ranking léxico lo dominaban "una", "el", "no" y dejaba fuera el manual de notas de crédito. Lo detectó la prueba de extremo a extremo, no el set de evaluación (sus preguntas son cortas): el set debe incluir preguntas con la forma de los casos reales.
- **Portal – recarga sin token al cerrar sesión:** el `effect` que carga el caso dependía sin querer de la señal de sesión (leída por el interceptor). Lo detectó el recorrido en el navegador.
- **Docker – la imagen de la API no construía:** el `.dockerignore` solo excluía `bin/` y `obj/` en la raíz, y las carpetas anidadas pisaban el `restore` del contenedor. Lo detectó la primera construcción real de las imágenes, que no pudo hacerse hasta tener Docker y espacio en disco. De paso apareció un *health check* del portal que apuntaba a IPv6.

## Ajustes posteriores a la primera entrega
- **Proveedor `auto`:** el RAG usa Ollama si lo encuentra y, si no, arranca con el generador extractivo. Motivo: que `docker compose up` le funcione al panel sin descargar 11 GB. Se midió también ese modo ([resultados](evaluacion-rag-sin-modelos.md)) para no presentar como equivalente algo que no lo es.
- **Umbral de anclaje por modelo de embeddings:** el de `bge-m3` (0,38) no sirve para hashing, que puntúa en otra escala (0,24).
- **`docker compose up` verificado** de extremo a extremo, con y sin Ollama.

## Qué se priorizó
1. **Que el flujo completo funcione:** el cliente registra un caso → el analista pide la sugerencia → la IA responde con fuentes → el analista edita y aprueba → el cliente la ve.
2. **Las reglas del enunciado como reglas de dominio con pruebas:** flujo de estados, cierre sin respuesta, visibilidad por rol, aprobación solo por analista.
3. **Anclaje y seguridad del RAG medibles**, no declarados: abstención y bloqueo de inyección forman parte del set de evaluación.
4. **Comportamiento ante fallos:** qué ve el analista cuando la IA no está disponible.

## Qué quedó por fuera y por qué

| Recorte | Motivo | Qué haría con más tiempo |
|---|---|---|
| PostgreSQL / SQL Server | SQLite evita un contenedor y no cambia el diseño (EF Core + migraciones) | Azure SQL con pruebas de integración sobre Testcontainers |
| Registro de usuarios, refresh tokens, cierre de sesión en servidor | No lo pide el enunciado; usuarios de demostración sembrados | Entra External ID (ver arquitectura) |
| OpenTelemetry / Langfuse | Se cubrió con logs JSON e id de correlación entre servicios | Trazas distribuidas y tablero de costo y calidad |
| Re-ranking con cross-encoder | La búsqueda híbrida ya da hit rate 1,00 en el set; un re-ranker añade latencia y un modelo más | Evaluarlo con un set de 100+ preguntas reales |
| Juez LLM (RAGAS) en la evaluación | Métricas propias y deterministas: corren en segundos y sin modelo adicional | Fidelidad con juez LLM y set ampliado, en CI |
| Memoria conversacional expuesta en el portal | El RAG la soporta por `caso_id`, pero el portal pide una sugerencia por caso, no un chat libre | Chat de seguimiento del analista con el asistente |
| Bandeja de pendientes del analista y guard de rol propio | El listado ya marca "IA por revisar"; el guard por rol se aplica a "Nuevo caso" (solo Cliente) | Épica E4 del plan |
| Pruebas E2E del portal (Playwright) | Se priorizaron pruebas unitarias de servicio, interceptor, guards y componentes | Un flujo E2E feliz en CI |
| Tablas de los PDF | Se aplanan a texto | Extracción estructurada (Document Intelligence) |

## Decisiones que conviene conocer al evaluar
- **Solo el analista puede pedir la sugerencia.** El caso de negocio dice que el asistente sugiere y el analista decide si envía: mostrarle al cliente un botón cuyo resultado no puede ver sería confuso.
- **El cliente recibe 404 (no 403) en casos ajenos**, para no revelar que existen.
- **Las sugerencias descartadas se conservan** (visibles solo para el analista): son la materia prima para mejorar el RAG.
- **Mediador propio en vez de MediatR:** cambió a licencia comercial y solo se necesitaban despacho y pipeline.
- **.NET 10 (LTS vigente) y Angular 21.** Angular 22 exige un Node más reciente que el instalado en el equipo de trabajo.

## Limitaciones conocidas
Ver la sección "Estado de la verificación" del [README](../README.md): ahí se indica qué se ejecutó y qué no pudo comprobarse en el equipo de trabajo.
