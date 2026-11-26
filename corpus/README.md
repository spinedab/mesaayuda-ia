# Corpus

No se recibió el paquete de manuales, así que —como permite el enunciado— se usa
**documentación pública de Odoo 17 en español** (módulo de Contabilidad y localización Colombia).

- Fuente: <https://www.odoo.com/documentation/17.0/es/applications/finance.html>
- Licencia: [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) © Odoo S.A.
- 10 documentos: 8 en Markdown y 2 en PDF (para ejercitar ambos lectores).
- Reproducible con `python rag-service/scripts/descargar_corpus.py`.

Algunas páginas tienen párrafos sin traducir (inglés) en el original; se conservan tal cual:
es ruido realista y por eso el modelo de embeddings elegido es multilingüe (`bge-m3`).
