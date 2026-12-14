"""Configuração da Clínica Web, lida de variáveis de ambiente com valores locais padrão."""

import os
from pathlib import Path

from sqlalchemy.engine import URL

_RAIZ_REPO = Path(__file__).resolve().parents[3]


def _do_env_local(chave: str) -> str | None:
    """Lê uma chave do .env na raiz do repositório (o mesmo usado pelo Docker Compose)."""
    arquivo = _RAIZ_REPO / ".env"
    if not arquivo.exists():
        return None
    for linha in arquivo.read_text(encoding="utf-8").splitlines():
        if linha.startswith(f"{chave}="):
            return linha.split("=", 1)[1].strip()
    return None


CADASTRO_ANIMAL_URL = os.getenv("CADASTRO_ANIMAL_URL", "http://localhost:5100/")
TUTOR_WEB_URL = os.getenv("TUTOR_WEB_URL", "http://localhost:5200/")

DB_URL = URL.create(
    "postgresql+psycopg",
    username=os.getenv("POSTGRES_USER", "postgres"),
    password=os.getenv("POSTGRES_PASSWORD") or _do_env_local("POSTGRES_PASSWORD"),
    host=os.getenv("POSTGRES_HOST", "localhost"),
    port=int(os.getenv("POSTGRES_PORT", "5432")),
    database=os.getenv("POSTGRES_DB", "mypetvet"),
)

# Todas as tabelas desta aplicação ficam neste schema (ADR-001, decisão 4).
SCHEMA = "clinica"
