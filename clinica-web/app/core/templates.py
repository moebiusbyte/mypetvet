"""Jinja2 com uma pasta de views por módulo (ADR-001).

Cada módulo registra o prefixo da sua pasta views/. Exemplo: "cadastro/consulta.html"
é o arquivo app/modulos/cadastro/views/consulta.html. O layout comum fica em
"core/base.html" (app/core/views/base.html).
"""

from datetime import date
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
    "catalogo": FileSystemLoader(APP_DIR / "modulos" / "catalogo" / "views"),
    "vacinacao": FileSystemLoader(APP_DIR / "modulos" / "vacinacao" / "views"),
    "documentos": FileSystemLoader(APP_DIR / "modulos" / "documentos" / "views"),
    "acesso": FileSystemLoader(APP_DIR / "modulos" / "acesso" / "views"),
})

_env = Environment(loader=_loader, autoescape=select_autoescape())
# Datas com hora vêm do banco em UTC; na tela, mostrar no fuso do computador.
_env.filters["local"] = lambda dt: dt.astimezone() if dt is not None else None


def _data_br(valor) -> str:
    """date ou texto ISO ("2027-12-10", como fica nas versões em JSON) -> "10/12/2027"."""
    if isinstance(valor, str):
        valor = date.fromisoformat(valor)
    return valor.strftime("%d/%m/%Y")


_env.filters["data_br"] = _data_br

templates = Jinja2Templates(env=_env)
