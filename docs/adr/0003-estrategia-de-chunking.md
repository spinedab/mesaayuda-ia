# ADR 0003 – Chunking por estructura, 900 caracteres con 150 de solapamiento

**Estado:** aceptada

## Contexto
Los manuales son procedimentales: secciones cortas con pasos numerados ("Emitir una nota de crédito"). Un fragmento debe poder citarse (documento + sección o página) y ser entendible por sí solo. El LLM local tiene ventana pequeña (4 096 tokens).

## Decisión
1. **Frontera primaria = estructura del documento:** encabezado en Markdown (se conserva la ruta `H1 > H2 > H3`), página en PDF.
2. **Tamaño máximo 900 caracteres (~225 tokens):** las secciones más largas se parten por párrafo → línea → frase, nunca a mitad de palabra.
3. **Solapamiento 150 caracteres (~17 %):** evita perder el paso que queda justo en el corte.
4. **Secciones menores a 200 caracteres** se fusionan con la siguiente del mismo documento (un título con una línea no aporta al índice).
5. **Encabezado contextual:** al calcular el embedding se antepone la ruta de títulos; el texto citado no se altera.

## Por qué estos números
- Con este corte los 131 fragmentos del corpus miden en promedio ~600 caracteres: la mayoría de procedimientos cabe entera en un fragmento.
- k = 4 fragmentos × ~225 tokens ≈ 900 tokens de contexto: deja margen para instrucciones, historial y respuesta dentro de 4 096 tokens, y mantiene bajo el costo por consulta (~1 200 tokens medidos en la evaluación).
- Fragmentos pequeños dan citas precisas: el analista verifica un párrafo, no una página.

## Alternativas descartadas
- **Tamaño fijo por tokens (p. ej. 512/50):** simple, pero corta procedimientos por la mitad y pierde la sección como metadato.
- **Chunking semántico (por similitud entre frases):** más cómputo en ingesta y resultados menos predecibles; la estructura del manual ya da buenas fronteras.
- **Documento padre / small-to-big:** útil con secciones largas; se deja como mejora si el corpus real las tiene.

## Consecuencias
- (−) Las tablas de los PDF se aplanan a texto; con más tiempo se extraerían como Markdown (p. ej. con `pymupdf4llm` o Azure Document Intelligence).
- Tamaño y solapamiento son configuración (`RAG_CHUNK_TAMANO`, `RAG_CHUNK_SOLAPAMIENTO`); cambiarlos invalida la huella del índice y fuerza la reingesta.
