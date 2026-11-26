# Estándares de equipo

## Estrategia de ramas
- **Trunk-based:** `main` siempre desplegable y protegida. Ramas cortas (`feat/…`, `fix/…`, `chore/…`) que viven menos de 2 días.
- **Commits convencionales** (`feat(rag): …`), pequeños y con un solo propósito. *Squash merge* para que `main` cuente una historia legible.
- Lo que no está terminado entra detrás de una **bandera de funcionalidad**, no en una rama larga.
- Versionado y despliegue desde `main` con etiquetas; un *hotfix* es una rama corta más, no un flujo aparte.

## Definición de hecho
Una historia está hecha cuando:
1. Cumple los criterios de aceptación y fue demostrada en el ambiente de pruebas.
2. Tiene pruebas automáticas de lo que cambia (reglas de negocio → unitarias; endpoints → integración; RAG → la evaluación no empeora).
3. El CI pasa: compilación sin advertencias, pruebas, análisis estático y escaneo de secretos y dependencias.
4. Registra lo necesario para operar: logs estructurados con id de correlación y errores como `ProblemDetails`.
5. Actualiza OpenAPI/README, y un ADR si cambia una decisión de arquitectura.
6. Fue revisada y aprobada por otra persona, y no deja secretos ni datos de clientes en código, logs o prompts.

## Criterios de code review
- **Tamaño:** PR de menos de ~400 líneas; si es más grande, se divide.
- **Qué se revisa, en orden:** ¿hace lo que dice y hay una prueba que lo demuestre? → seguridad y datos (autorización por rol, validación de entradas, PII) → diseño (¿respeta la dirección de dependencias?, ¿la regla está en el dominio?) → legibilidad.
- **Qué no se discute en el PR:** formato y estilo (lo deciden `dotnet format`, ESLint/Prettier y Ruff en CI).
- **Tiempos:** primera respuesta en menos de un día hábil. Comentarios con prefijo (`bloqueante:`, `sugerencia:`, `pregunta:`) para que quede claro qué impide fusionar.
- **Dos revisores** cuando el PR toca autenticación, contratos entre servicios, migraciones de datos o prompts.

## Gobierno de los asistentes de IA
Los asistentes están permitidos y recomendados; la responsabilidad no se delega.

| Regla | Cómo se cumple |
|---|---|
| **Quien fusiona responde por el código**, lo haya escrito una persona o una IA | El autor debe poder explicar cada línea en la revisión; "lo generó la IA" no es respuesta |
| **Nada de secretos ni datos de clientes en un prompt** | Solo herramientas aprobadas con contrato empresarial (sin entrenamiento con nuestro código); escaneo de secretos en *pre-commit* y CI |
| **El código generado pasa las mismas puertas** | Mismas pruebas, revisión y análisis estático; las pruebas generadas se revisan con el mismo rigor que el código |
| **Dependencias sugeridas por IA se verifican** | Que existan, estén mantenidas y tengan licencia compatible (riesgo de paquetes inventados) |
| **Transparencia** | El PR indica si hubo uso sustancial de IA y qué se verificó a mano |
| **Contexto compartido** | Archivo de instrucciones del repositorio (convenciones, arquitectura, comandos) versionado, para que todos los asistentes produzcan código coherente |
| **Aprendizaje** | Los juniors resuelven primero y luego contrastan con la IA; en retrospectiva se revisa dónde ayudó y dónde introdujo defectos |

Los **prompts de producto** (el prompt de sistema del RAG) son código: viven en el repositorio, se revisan en PR y no se cambian sin correr la evaluación.
