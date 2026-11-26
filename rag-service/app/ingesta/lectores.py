"""Lectura de documentos. Cada lector devuelve secciones (título, página, texto) ya limpias."""
from __future__ import annotations

import re
import unicodedata
from dataclasses import dataclass
from pathlib import Path

from pypdf import PdfReader


@dataclass(frozen=True)
class Seccion:
    documento: str
    titulo: str
    pagina: int | None
    texto: str


def limpiar(texto: str) -> str:
    """Normaliza Unicode, quita comentarios HTML, guiones de corte y espacios sobrantes."""
    texto = unicodedata.normalize("NFKC", texto)
    texto = re.sub(r"<!--.*?-->", "", texto, flags=re.S)
    texto = texto.replace("­", "").replace("​", "")
    texto = re.sub(r"(\w)-\n(\w)", r"\1\2", texto)  # palabras partidas al final de línea (PDF)
    texto = re.sub(r"[ \t]+", " ", texto)
    texto = re.sub(r" ?\n ?", "\n", texto)
    texto = re.sub(r"\n{3,}", "\n\n", texto)
    return texto.strip()


def leer_markdown(ruta: Path) -> list[Seccion]:
    """Divide por encabezados y conserva la ruta de títulos ("H1 > H2") como sección."""
    secciones: list[Seccion] = []
    jerarquia: list[str] = []
    buffer: list[str] = []

    def volcar() -> None:
        texto = limpiar("\n".join(buffer))
        if texto:
            secciones.append(Seccion(ruta.name, " > ".join(jerarquia) or ruta.stem, None, texto))
        buffer.clear()

    for linea in ruta.read_text(encoding="utf-8").splitlines():
        encabezado = re.match(r"^(#{1,6})\s+(.*\S)\s*$", linea)
        if encabezado:
            volcar()
            nivel = len(encabezado.group(1))
            jerarquia[:] = jerarquia[: nivel - 1] + [encabezado.group(2).strip("# ").strip()]
        else:
            buffer.append(linea)
    volcar()
    return secciones


def leer_pdf(ruta: Path) -> list[Seccion]:
    """Una sección por página; el metadato citado es el número de página."""
    secciones: list[Seccion] = []
    titulo_documento = ruta.stem
    for numero, pagina in enumerate(PdfReader(str(ruta)).pages, start=1):
        texto = limpiar(pagina.extract_text() or "")
        if not texto:
            continue
        primera_linea = texto.split("\n", 1)[0][:80]
        if numero == 1:
            titulo_documento = primera_linea
        titulo = primera_linea if numero == 1 else f"{titulo_documento} > {primera_linea}"
        secciones.append(Seccion(ruta.name, titulo, numero, texto))
    return secciones


LECTORES = {".md": leer_markdown, ".markdown": leer_markdown, ".pdf": leer_pdf}


def leer_corpus(directorio: Path) -> list[Seccion]:
    secciones: list[Seccion] = []
    for ruta in sorted(directorio.iterdir()):
        lector = LECTORES.get(ruta.suffix.lower())
        if lector and ruta.name.lower() != "readme.md":
            secciones.extend(lector(ruta))
    return secciones
