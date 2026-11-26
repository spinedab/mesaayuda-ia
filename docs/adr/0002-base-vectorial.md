# ADR 0002 – FAISS en proceso + BM25 con fusión RRF

**Estado:** aceptada (para la prueba) · reemplazo previsto en producción

## Contexto
El corpus son 10 manuales (130 fragmentos). La solución debe levantarse con un comando en el equipo del panel, sin cuentas de nube. Las preguntas de soporte mezclan lenguaje natural ("no me cuadra el cierre") con términos exactos (CUFE, NIT, `RINV/2025/0004`).

## Decisión
- **Vectorial:** FAISS `IndexFlatIP` sobre vectores normalizados (coseno exacto), persistido en disco junto a los metadatos.
- **Léxico:** BM25 (`rank-bm25`) sobre el mismo texto, sin tildes ni palabras vacías (en preguntas largas el ruido de "una", "el", "no" desplazaba al documento correcto).
- **Fusión:** Reciprocal Rank Fusion (k = 60) de los 12 mejores de cada lado; se entregan los 4 mejores.
- **Embeddings:** `bge-m3` vía Ollama (multilingüe, 1024 dimensiones): el corpus real tiene párrafos en inglés sin traducir.

## Por qué
- Con cientos de fragmentos la búsqueda exacta tarda microsegundos; un índice aproximado (HNSW) añadiría error de recall sin ganar nada.
- BM25 rescata identificadores y siglas que el embedding diluye; RRF combina ambos rankings sin tener que calibrar pesos entre escalas distintas.
- Cero infraestructura adicional: un contenedor menos que mantener y que puede fallar en la demo.

## Alternativas descartadas
| Opción | Motivo |
|---|---|
| pgvector | Buena opción si la API usara PostgreSQL; aquí obligaba a levantar un motor solo para 130 vectores |
| Qdrant / Chroma | Otro servicio (o dependencias pesadas) sin beneficio a esta escala |
| Azure AI Search | Es el destino en producción, pero exige cuenta de nube para evaluar la prueba |

## Consecuencias
- (−) El índice vive en memoria de un proceso: no escala horizontalmente ni soporta filtros por tenant, y reindexar es total. Aceptable hasta ~100 k fragmentos.
- (→) `AlmacenVectorial` expone solo `buscar/guardar/cargar`; migrar a Azure AI Search (híbrido nativo + filtros + semantic ranker) cambia una clase.
- Medido: hit rate@4 = 1.00 y MRR = 0.95 en el set de evaluación ([resultados](../evaluacion-rag.md)).
