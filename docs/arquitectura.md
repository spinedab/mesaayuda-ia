# Arquitectura

## C4 nivel 1 – Contexto

```mermaid
flowchart LR
    cliente([Cliente<br/>registra y sigue sus casos])
    analista([Analista de soporte<br/>revisa y publica respuestas])
    sistema[[MesaAyuda IA]]
    llm[(Proveedor de LLM y embeddings<br/>Ollama local · Azure OpenAI en prod)]
    manuales[(Manuales del producto<br/>PDF y Markdown)]

    cliente -->|HTTPS| sistema
    analista -->|HTTPS| sistema
    sistema -->|prompt + contexto| llm
    manuales -->|ingesta| sistema
```

## C4 nivel 2 – Contenedores (lo construido)

```mermaid
flowchart TB
    usuario([Cliente / Analista])
    subgraph compose[docker compose]
        web[Portal web<br/>Angular 21 + Material · nginx]
        api[API de casos<br/>ASP.NET Core 10 · Clean Architecture]
        rag[Servicio RAG<br/>FastAPI · Python 3.12]
        db[(SQLite<br/>EF Core + migraciones)]
        idx[(Índice FAISS + BM25<br/>en disco)]
        ollama[Ollama<br/>bge-m3 + LLM]
    end
    corpus[/corpus: PDF y Markdown/]

    usuario -->|HTTPS| web
    web -->|/api · JSON y SSE · JWT| api
    api -->|EF Core| db
    api -->|HTTP + API key + X-Correlation-Id<br/>timeout · reintentos · circuit breaker| rag
    rag --> idx
    rag -->|embeddings y chat| ollama
    corpus -->|ingesta| rag
```

- **Única puerta de entrada:** el navegador solo habla con la API .NET (nginx hace de proxy de `/api`). El RAG no publica puerto y exige una API key compartida.
- **Human-in-the-loop:** la IA nunca responde al cliente. Genera un borrador (`Sugerida`) con fuentes; el analista lo aprueba, edita o descarta.
- **Trazabilidad:** el `traceId` de la petición viaja al RAG como `X-Correlation-Id` y aparece en los logs JSON de ambos servicios y en cada `ProblemDetails`.

## Producción en Azure

```mermaid
flowchart TB
    usuario([Usuarios]) --> fd[Azure Front Door + WAF]
    fd --> swa[Static Web Apps<br/>portal Angular]
    fd --> apim[API Management<br/>cuotas y versionado]
    apim --> api[Container Apps: API .NET<br/>2+ réplicas, autoescalado]
    api --> sql[(Azure SQL Database)]
    api -->|red interna| rag[Container Apps: servicio RAG<br/>ingress interno]
    rag --> search[(Azure AI Search<br/>vectorial + BM25 + semantic ranker)]
    rag --> aoai[Azure OpenAI<br/>chat + embeddings]
    blob[(Blob Storage: manuales)] -->|Event Grid| job[Container Apps Job<br/>ingesta incremental]
    job --> search
    api & rag --> kv[Key Vault + Managed Identity]
    api & rag --> ai[Application Insights<br/>OpenTelemetry]
    usuario -.->|inicio de sesión| entra[Microsoft Entra External ID]
```

| Hoy (prueba) | Producción | Por qué cambia |
|---|---|---|
| JWT propio + usuarios demo | Entra External ID (OIDC) | No custodiar contraseñas; MFA y SSO corporativo |
| SQLite | Azure SQL (o PostgreSQL Flexible) | Concurrencia, respaldos, alta disponibilidad |
| FAISS en disco | Azure AI Search | Índice gestionado, híbrido nativo, filtros por producto/versión/tenant |
| Ollama local | Azure OpenAI (misma interfaz `LLM`/`Embedder`) | SLA, capacidad, datos dentro del tenant |
| Ingesta al arrancar | Job disparado por cambios en Blob | Reindexar solo lo que cambia, sin reiniciar el servicio |
| Secretos en `.env` | Key Vault + Managed Identity | Rotación y cero secretos en configuración |
| Logs JSON + id de correlación | OpenTelemetry → Application Insights | Trazas distribuidas, alertas y tableros de costo/calidad |

El despliegue iría con Bicep/Terraform y revisiones de Container Apps (blue/green con porcentaje de tráfico).
