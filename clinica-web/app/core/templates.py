"""Jinja2 com uma pasta de views por módulo (ADR-001).

Cada módulo registra o prefixo da sua pasta views/. Exemplo: "cadastro/consulta.html"
é o arquivo app/modulos/cadastro/views/consulta.html. O layout comum fica em
"core/base.html" (app/core/views/base.html).
"""

from pathlib import Path

from fastapi.templating import Jinja2Templates
from jinja2 import Environment, FileSystemLoader, PrefixLoader, select_autoescape

APP_DIR = Path(__file__).resolve().parent.parent

_loader = PrefixLoader({
    "core": FileSystemLoader(APP_DIR / "core" / "views"),
    "cadastro": FileSystemLoader(APP_DIR / "modulos" / "cadastro" / "views"),
    "clinicas": FileSystemLoader(APP_DIR / "modulos" / "clinicas" / "views"),
})

templates = Jinja2Templates(env=Environment(loader=_loader, autoescape=select_autoescape()))
