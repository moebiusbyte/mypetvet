"""Alembic: aplica as migrações do schema "clinica".

Comandos (na pasta clinica-web, com o .venv ativo):
    alembic revision --autogenerate -m "descricao"   # gera migração a partir dos models
    alembic upgrade head                             # aplica as pendentes
"""

from logging.config import fileConfig

from alembic import context
from sqlalchemy import text

from app.core.config import SCHEMA
from app.core.db import Base, engine

# Importar os models de cada módulo para o autogenerate enxergá-los.
import app.modulos.catalogo.models  # noqa: F401
import app.modulos.clinicas.models  # noqa: F401
import app.modulos.documentos.models  # noqa: F401
import app.modulos.prontuario.models  # noqa: F401
import app.modulos.receituario.models  # noqa: F401
import app.modulos.vacinacao.models  # noqa: F401
import app.modulos.veterinarios.models  # noqa: F401

config = context.config
if config.config_file_name is not None:
    fileConfig(config.config_file_name)

target_metadata = Base.metadata


def incluir_objeto(objeto, nome, tipo, reflected, compare_to):
    # Só olha o schema desta aplicação; o de cadastro_animal pertence a outro serviço.
    if tipo == "table":
        return objeto.schema == SCHEMA
    return True


def run_migrations_online() -> None:
    with engine.connect() as conn:
        conn.execute(text(f'CREATE SCHEMA IF NOT EXISTS "{SCHEMA}"'))
        conn.commit()
        context.configure(
            connection=conn,
            target_metadata=target_metadata,
            include_schemas=True,
            include_object=incluir_objeto,
            version_table="alembic_version",
            version_table_schema=SCHEMA,
        )
        with context.begin_transaction():
            context.run_migrations()


if context.is_offline_mode():
    raise SystemExit("Modo offline não é usado neste projeto: rode com o banco disponível.")
run_migrations_online()
