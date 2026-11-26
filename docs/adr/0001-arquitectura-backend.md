# ADR 0001 – Clean Architecture con CQRS en la API .NET

**Estado:** aceptada

## Contexto
La API tiene reglas de negocio propias (flujo de estados, aprobación de respuestas de IA) y dependencias que van a cambiar: la base de datos (SQLite → Azure SQL), el proveedor de identidad y el servicio de IA. El equipo previsto es de 4 personas trabajando en paralelo.

## Decisión
**Clean Architecture** en cuatro proyectos, con la regla de dependencia hacia adentro verificada por las referencias de proyecto:

| Proyecto | Contiene | Depende de |
|---|---|---|
| `Dominio` | `Caso` (raíz de agregado), `Respuesta`, reglas de negocio | nada |
| `Aplicacion` | Casos de uso (comandos/consultas), validadores, puertos | Dominio |
| `Infraestructura` | EF Core, JWT, cliente HTTP del RAG | Aplicacion |
| `Api` | Controladores, ProblemDetails, composición | Aplicacion, Infraestructura |

Patrones de diseño y dónde están:

- **CQRS + Mediator:** `IComando`/`IConsulta` → `IManejador`, despachados por `Despachador` (`Aplicacion/Comun`). Es un mediador propio de ~40 líneas: MediatR pasó a licencia comercial y solo se necesitaba despacho + pipeline.
- **Decorator (pipeline):** `ComportamientoLogging` y `ComportamientoValidacion` envuelven cada caso de uso.
- **Repository y Unit of Work:** `ICasoRepositorio`, `IUnidadDeTrabajo` (implementada por el `DbContext`).
- **Ports & Adapters / Anti-corruption layer:** `IAsistenteIa` es el puerto; `ClienteRag` traduce el contrato snake_case del servicio Python y convierte fallos de red en `ServicioIaNoDisponibleException`.
- **Aggregate + Factory methods:** las respuestas solo se crean y cambian a través de `Caso` (`RegistrarSugerenciaIa`, `AprobarSugerencia`).
- **Strategy (resiliencia):** timeout total → reintentos con backoff → circuit breaker → timeout por intento, con `Microsoft.Extensions.Http.Resilience`.

## Alternativas descartadas
- **N-capas:** más rápida de arrancar, pero las reglas terminan en servicios acoplados a EF y no se pueden probar sin base de datos.
- **Vertical Slice:** excelente para CRUD con poca regla compartida; aquí el agregado `Caso` concentra reglas que usan varios casos de uso y se duplicarían entre slices. Se adopta su mejor idea: un archivo por caso de uso con su validador y manejador juntos.
- **Hexagonal / Onion:** equivalentes en la práctica; Clean es la variante más conocida en el ecosistema .NET, lo que reduce la curva de entrada del equipo.

## Consecuencias
- (+) Las reglas de negocio tienen pruebas unitarias sin infraestructura; cambiar SQLite, el proveedor de identidad o el RAG toca un solo proyecto.
- (−) Más archivos y mapeos que un CRUD directo. Se acepta: es el costo de que cuatro personas puedan trabajar sin pisarse.
