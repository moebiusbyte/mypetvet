"""Models do módulo prontuario (ADR-004).

O atendimento guarda o ID do pet, que pertence ao Cadastro Animal (outro serviço):
por isso pet_id não tem chave estrangeira. Clínica e veterinário são desta aplicação.
"""

import uuid
from datetime import date, datetime
from decimal import Decimal

from sqlalchemy import Date, DateTime, ForeignKey, Integer, Numeric, String, Text, UniqueConstraint, func
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column

from app.core.db import Base


class Atendimento(Base):
    __tablename__ = "atendimentos"

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    pet_id: Mapped[uuid.UUID] = mapped_column(index=True)
    clinica_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.clinicas.id", ondelete="RESTRICT"), index=True)
    veterinario_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.veterinarios.id", ondelete="RESTRICT"))

    data: Mapped[date] = mapped_column(Date)
    motivo: Mapped[str] = mapped_column(String(300))
    anamnese: Mapped[str | None] = mapped_column(Text)
    peso_kg: Mapped[Decimal | None] = mapped_column(Numeric(6, 2))
    temperatura_c: Mapped[Decimal | None] = mapped_column(Numeric(4, 1))
    diagnostico: Mapped[str | None] = mapped_column(Text)
    conduta: Mapped[str | None] = mapped_column(Text)

    # Começa em 1 e sobe a cada edição; a versão anterior vai para atendimentos_versoes.
    versao: Mapped[int] = mapped_column(Integer, default=1)
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    atualizado_em: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), server_default=func.now(), onupdate=func.now())


class AtendimentoVersao(Base):
    """Como o atendimento estava antes de uma edição (ADR-004, decisão 4). Só recebe inserções."""

    __tablename__ = "atendimentos_versoes"
    __table_args__ = (UniqueConstraint("atendimento_id", "versao", name="uq_atendimentos_versoes"),)

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    atendimento_id: Mapped[uuid.UUID] = mapped_column(
        ForeignKey("clinica.atendimentos.id", ondelete="RESTRICT"), index=True)
    versao: Mapped[int] = mapped_column(Integer)
    dados: Mapped[dict] = mapped_column(JSONB)
    substituida_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    substituida_por: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.veterinarios.id", ondelete="RESTRICT"))
