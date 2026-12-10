"""Conexão com o PostgreSQL e base dos models SQLAlchemy."""

from collections.abc import Iterator

from sqlalchemy import MetaData, create_engine
from sqlalchemy.orm import DeclarativeBase, Session, sessionmaker

from app.core.config import DB_URL, SCHEMA

engine = create_engine(DB_URL, pool_pre_ping=True, connect_args={"connect_timeout": 5})
SessionLocal = sessionmaker(engine, expire_on_commit=False)


class Base(DeclarativeBase):
    """Base de todos os models da Clínica Web: tabelas criadas no schema "clinica"."""

    metadata = MetaData(schema=SCHEMA)


def sessao() -> Iterator[Session]:
    """Dependência do FastAPI: uma sessão por requisição."""
    with SessionLocal() as s:
        yield s
