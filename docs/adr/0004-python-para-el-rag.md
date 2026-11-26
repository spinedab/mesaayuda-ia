# ADR 0004 – El RAG es un microservicio en Python, no Semantic Kernel dentro de la API .NET

**Estado:** aceptada

## Contexto
La API de casos es .NET. El RAG necesita lectura de PDF, embeddings, índice vectorial, BM25 y un ciclo rápido de evaluación y ajuste. El equipo tendrá un perfil Python/datos.

## Decisión
Servicio **FastAPI** independiente, sin framework de orquestación (ni LangChain ni LlamaIndex): ~1 100 líneas tipadas donde cada paso —recuperar, anclar, generar, validar— es explícito y tiene prueba. La API .NET lo consume por HTTP detrás del puerto `IAsistenteIa`.

## Por qué
- **Ecosistema:** FAISS, `rank-bm25`, `pypdf`, RAGAS, re-rankers y casi toda la investigación de RAG salen primero (o solo) en Python.
- **Ciclos de vida distintos:** prompts, chunking y modelos cambian semanalmente y se validan con el script de evaluación; la API de casos cambia con el negocio. Separarlos permite desplegar y escalar cada uno por su cuenta (el RAG es intensivo en CPU/GPU, la API en E/S).
- **Aislamiento de fallos:** si el LLM se cae, la mesa de ayuda sigue funcionando; la API responde 503 controlado y el analista contesta a mano.
- **Sin framework:** para un pipeline lineal, LangChain añade capas que ocultan el prompt y dificultan depurar. Se reconsidera si aparecen agentes o herramientas.

## Alternativas descartadas
- **Semantic Kernel en .NET:** un solo lenguaje y despliegue, y buena integración con Azure OpenAI. Se descarta por el ecosistema de evaluación/recuperación más limitado y porque ata el ritmo del RAG al de la API.
- **Todo en Python:** se pierde lo que .NET da a la parte transaccional (EF Core, tipado, autenticación) y la experiencia del equipo.

## Consecuencias
- (−) Un salto de red más y dos stacks que operar. Se mitiga con timeout + reintentos + circuit breaker, API key interna, id de correlación compartido y contrato JSON cubierto por pruebas en ambos lados.
- (−) El contrato entre servicios puede divergir: siguiente paso, generar el cliente .NET desde el OpenAPI del RAG en CI.
