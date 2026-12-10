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
    "veterinarios": FileSystemLoader(APP_DIR / "modulos" / "veterinarios" / "views"),
    "prontuario": FileSystemLoader(APP_DIR / "modulos" / "prontuario" / "views"),
    "receituario": FileSystemLoader(APP_DIR / "modulos" / "receituario" / "views"),
})

_env = Environment(loader=_loader, autoescape=select_autoescape())
# Datas com hora vêm do banco em UTC; na tela, mostrar no fuso do computador.
_env.filters["local"] = lambda dt: dt.astimezone() if dt is not None else None

templates = Jinja2Templates(env=_env)
