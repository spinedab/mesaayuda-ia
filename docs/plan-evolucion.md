# Plan de evolución a 3 meses

**Equipo:** 2 .NET (N1, N2) · 1 Angular (A) · 1 Python/datos (P). Sprints de 2 semanas, tablero único y demo al cierre de cada sprint.
**Objetivo del trimestre:** pasar de prototipo a piloto en producción con un grupo de analistas reales, midiendo cuántas sugerencias se publican sin editar.

## Épicas y orden

| # | Épica | Responsable | Sprints | Depende de |
|---|---|---|---|---|
| E1 | **Base de producción:** Azure SQL, Entra External ID, Key Vault, IaC (Bicep), despliegue continuo a un ambiente de pruebas | N1 (+N2) | 1–2 | — |
| E2 | **RAG de producción:** Azure OpenAI y Azure AI Search detrás de las interfaces actuales; ingesta incremental desde Blob | P | 1–3 | E1 (red y secretos) |
| E3 | **Calidad medible:** set de evaluación de 100+ preguntas reales, juez LLM, evaluación en CI que bloquea regresiones | P (+ analistas) | 2–4 | — |
| E4 | **Flujo del analista:** bandeja de pendientes, asignación, SLA por prioridad, notificaciones al cliente | N2 + A | 2–4 | E1 |
| E5 | **Observabilidad y costos:** OpenTelemetry extremo a extremo, tablero de tokens/latencia/abstención, presupuesto por cliente | N1 + P | 3–4 | E1, E2 |
| E6 | **Ciclo de retroalimentación:** registrar si la sugerencia se aprobó, editó o descartó y usarlo para mejorar recuperación y prompts | P + N2 + A | 4–5 | E3, E4 |
| E7 | **Piloto y endurecimiento:** pruebas de carga, pruebas de seguridad (inyección, fuga entre clientes), accesibilidad AA, guía de operación | Todos | 5–6 | Todas |

**Por qué este orden:** E1 primero porque todo lo demás necesita dónde desplegarse y cómo autenticarse. E2 y E3 arrancan en paralelo porque no se puede mejorar el RAG sin medirlo. E6 llega cuando ya hay uso real que aprovechar.

## Reparto del trabajo
- **N1** es dueño de plataforma (infraestructura, seguridad, CI/CD); **N2** del dominio de casos. Se revisan los PR entre sí para que ninguno sea punto único de fallo.
- **A** es dueño del portal y del sistema de diseño. El contrato lo fija el OpenAPI de la API (cliente TypeScript generado), así no se bloquea esperando al backend.
- **P** es dueño del RAG y de la evaluación. Como es el único en Python, N1 revisa sus PR y aprende a operar el servicio (documento de operación + pareo quincenal).
- **Líder técnico:** arquitectura y ADR, revisión de PR de riesgo (seguridad, contratos, prompts), relación con soporte para conseguir el set de preguntas reales.

## Riesgos del plan

| Riesgo | Señal temprana | Mitigación |
|---|---|---|
| Un solo perfil Python (factor bus = 1) | PR del RAG sin revisor | Rotación de revisión con N1, documentación de operación, RAG sin framework para que sea legible |
| La calidad no mejora al pasar al corpus real (manuales largos, tablas, versiones) | Hit rate cae en el set ampliado | E3 antes de optimizar; presupuesto del sprint 3 reservado para chunking y re-ranking |
| Cuotas o costo de Azure OpenAI mayores a lo previsto | Tokens por caso crecen sprint a sprint | Caché, límites por usuario (ya existen), modelo pequeño por defecto y grande solo si la confianza es baja |
| Los analistas no adoptan la herramienta | Menos del 30 % de sugerencias publicadas | Analistas en las demos desde el sprint 1; E6 mide y prioriza lo que les estorba |
| Migración de identidad retrasa todo | E1 no cierra en el sprint 2 | Mantener el JWT propio detrás de una bandera hasta que Entra esté estable |
