"""Descarga el corpus público (documentación de Odoo 17 en español, CC BY-SA 3.0).

El enunciado permite usar documentación pública si no se recibe el paquete de manuales.
Este script deja el corpus reproducible: baja cada página, extrae el <article>,
lo convierte a Markdown (solo stdlib) y, para los documentos marcados como PDF,
lo imprime con Chrome headless para ejercitar también el lector de PDF.

Uso:  python scripts/descargar_corpus.py [--destino ../corpus]
"""
from __future__ import annotations

import argparse
import html
import re
import shutil
import subprocess
import tempfile
from html.parser import HTMLParser
from pathlib import Path

BASE = "https://www.odoo.com/documentation/17.0/es/applications/finance"

# (ruta en la documentación, nombre de archivo, formato)
DOCUMENTOS: list[tuple[str, str, str]] = [
    ("accounting/get_started", "01-contabilidad-primeros-pasos", "md"),
    ("accounting/customer_invoices", "02-facturas-de-cliente", "md"),
    ("accounting/customer_invoices/credit_notes", "03-notas-de-credito-y-reembolsos", "md"),
    ("accounting/customer_invoices/payment_terms", "04-terminos-de-pago", "md"),
    ("accounting/vendor_bills", "05-facturas-de-proveedor", "md"),
    ("accounting/payments", "06-pagos", "md"),
    ("accounting/bank/reconciliation", "07-conciliacion-bancaria", "md"),
    ("accounting/taxes", "08-impuestos", "md"),
    ("accounting/reporting/year_end", "09-cierre-de-anio-fiscal", "pdf"),
    ("fiscal_localizations/colombia", "10-localizacion-colombia", "pdf"),
]

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


class ArticuloAMarkdown(HTMLParser):
    """Conversor mínimo HTML -> Markdown para las páginas de Sphinx de Odoo."""

    OMITIR = {"script", "style", "nav", "img", "figure", "svg", "button"}

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.partes: list[str] = []
        self.omitiendo = 0
        self.listas: list[str] = []
        self.contador: list[int] = []
        self.en_pre = False

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        clases = dict(attrs).get("class") or ""
        if tag in self.OMITIR or "headerlink" in clases or "toctree-wrapper" in clases:
            self.omitiendo += 1
            return
        if self.omitiendo:
            if tag not in ("br", "hr", "input", "meta", "link"):
                self.omitiendo += 1
            return
        if re.fullmatch(r"h[1-6]", tag):
            self.partes.append("\n\n" + "#" * int(tag[1]) + " ")
        elif tag == "p":
            self.partes.append("\n\n")
        elif tag in ("ul", "ol"):
            self.listas.append(tag)
            self.contador.append(0)
        elif tag == "li":
            self.contador[-1] += 1
            sangria = "  " * (len(self.listas) - 1)
            marca = f"{self.contador[-1]}." if self.listas[-1] == "ol" else "-"
            self.partes.append(f"\n{sangria}{marca} ")
        elif tag in ("strong", "b"):
            self.partes.append("**")
        elif tag in ("em", "i"):
            self.partes.append("*")
        elif tag == "pre":
            self.en_pre = True
            self.partes.append("\n\n```\n")
        elif tag == "br":
            self.partes.append("\n")
        elif tag in ("td", "th"):
            self.partes.append(" | ")
        elif tag == "tr":
            self.partes.append("\n")

    def handle_endtag(self, tag: str) -> None:
        if self.omitiendo:
            self.omitiendo -= 1
            return
        if tag in ("ul", "ol") and self.listas:
            self.listas.pop()
            self.contador.pop()
            self.partes.append("\n")
        elif tag in ("strong", "b"):
            self.partes.append("**")
        elif tag in ("em", "i"):
            self.partes.append("*")
        elif tag == "pre":
            self.en_pre = False
            self.partes.append("\n```\n")

    def handle_data(self, data: str) -> None:
        if self.omitiendo:
            return
        self.partes.append(data if self.en_pre else re.sub(r"\s+", " ", data))

    def markdown(self) -> str:
        texto = "".join(self.partes).replace("¶", "")
        texto = re.sub(r"\*\*\s*\*\*", "", texto)
        texto = re.sub(r"[ \t]+\n", "\n", texto)
        texto = re.sub(r"(\n *(?:-|\d+\.))\n+ *", r"\1 ", texto)  # <li><p> -> viñeta en una línea
        texto = re.sub(r"\n ([^\n]+)\n", r"\n> **\1**\n", texto)  # títulos de avisos (Nota, Truco…)
        texto = re.sub(r"\n{3,}", "\n\n", texto)
        return texto.strip() + "\n"


def descargar(ruta: str) -> tuple[str, str]:
    url = f"{BASE}/{ruta}.html"
    # curl usa el almacén de certificados del sistema (el Python de python.org en macOS no).
    pagina = subprocess.run(
        ["curl", "-fsSL", "-m", "30", "-A", "Mozilla/5.0 corpus-fetch", url],
        check=True, capture_output=True,
    ).stdout.decode("utf-8")
    articulo = re.search(r"<article[^>]*>(.*?)</article>", pagina, re.S)
    if not articulo:
        raise RuntimeError(f"No se encontró <article> en {url}")
    return url, articulo.group(1)


def a_pdf(markdown: str, destino: Path) -> None:
    """Imprime el contenido limpio a PDF con Chrome headless (un <h2> por página lógica)."""
    cuerpo: list[str] = []
    for linea in markdown.replace("*", "").replace("> ", "").splitlines():
        m = re.match(r"(#{1,6}) (.*)", linea)
        if m:
            cuerpo.append(f"<h{len(m.group(1))}>{html.escape(m.group(2))}</h{len(m.group(1))}>")
        elif linea.strip():
            cuerpo.append(f"<p>{html.escape(linea)}</p>")
    documento = (
        "<html><head><meta charset='utf-8'><style>body{font:11pt/1.5 Helvetica;margin:2cm}"
        "h2{page-break-before:always}</style></head><body>" + "\n".join(cuerpo) + "</body></html>"
    )
    with tempfile.NamedTemporaryFile("w", suffix=".html", delete=False, encoding="utf-8") as f:
        f.write(documento)
    subprocess.run(
        [CHROME, "--headless=new", "--disable-gpu", "--no-pdf-header-footer",
         f"--print-to-pdf={destino}", f"file://{f.name}"],
        check=True, capture_output=True, timeout=120,
    )
    Path(f.name).unlink(missing_ok=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--destino", type=Path, default=Path(__file__).resolve().parents[2] / "corpus")
    args = parser.parse_args()
    args.destino.mkdir(parents=True, exist_ok=True)

    for ruta, nombre, formato in DOCUMENTOS:
        url, articulo = descargar(ruta)
        conversor = ArticuloAMarkdown()
        conversor.feed(articulo)
        markdown = conversor.markdown()
        if formato == "pdf" and shutil.which(CHROME) is None and not Path(CHROME).exists():
            formato = "md"  # sin Chrome se conserva como Markdown
        if formato == "pdf":
            a_pdf(markdown, args.destino / f"{nombre}.pdf")
        else:
            cabecera = f"<!-- Fuente: {url} | Licencia: CC BY-SA 3.0 (Odoo S.A.) -->\n\n"
            (args.destino / f"{nombre}.md").write_text(cabecera + markdown, encoding="utf-8")
        print(f"{nombre}.{formato}  ({len(markdown):>6} caracteres)  <- {url}")


if __name__ == "__main__":
    main()
