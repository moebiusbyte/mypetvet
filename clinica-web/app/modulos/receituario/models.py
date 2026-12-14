"""Models do módulo receituario (ADR-004).

A receita sempre pertence a um atendimento do prontuário (decisão 3). Na edição,
os itens anteriores ficam guardados em receitas_versoes (decisão 4).
"""

import uuid
from datetime import datetime

from sqlalchemy import DateTime, ForeignKey, Integer, String, Text, UniqueConstraint, func
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column, relationship

from app.core.db import Base


class Receita(Base):
    __tablename__ = "receitas"

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    # Uma receita por atendimento. FK pelo nome da tabela: este módulo não importa os models do prontuário.
    atendimento_id: Mapped[uuid.UUID] = mapped_column(
        ForeignKey("clinica.atendimentos.id", ondelete="RESTRICT"), unique=True)
    emitida_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    versao: Mapped[int] = mapped_column(Integer, default=1)
    atualizada_em: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), server_default=func.now(), onupdate=func.now())

    itens: Mapped[list["ItemReceita"]] = relationship(
        order_by="ItemReceita.ordem", cascade="all, delete-orphan", lazy="selectin")


class ItemReceita(Base):
    __tablename__ = "receita_itens"

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    receita_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.receitas.id", ondelete="CASCADE"), index=True)
    ordem: Mapped[int] = mapped_column(Integer)
    # Item do catálogo (ADR-005). Vazio só nas receitas antigas, de antes do catálogo.
    catalogo_item_id: Mapped[uuid.UUID | None] = mapped_column(
        ForeignKey("clinica.catalogo_itens.id", ondelete="RESTRICT"))
    # Nome como era na emissão: o histórico não muda se o catálogo mudar.
    medicamento: Mapped[str] = mapped_column(String(200))
    dose: Mapped[str] = mapped_column(String(100))
    via: Mapped[str | None] = mapped_column(String(50))
    frequencia: Mapped[str] = mapped_column(String(100))
    duracao: Mapped[str | None] = mapped_column(String(100))
    observacoes: Mapped[str | None] = mapped_column(Text)


class ReceitaVersao(Base):
    """Itens da receita como estavam antes de uma edição. Só recebe inserções."""

    __tablename__ = "receitas_versoes"
    __table_args__ = (UniqueConstraint("receita_id", "versao", name="uq_receitas_versoes"),)

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    receita_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.receitas.id", ondelete="RESTRICT"), index=True)
    versao: Mapped[int] = mapped_column(Integer)
    itens: Mapped[list] = mapped_column(JSONB)
    substituida_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    substituida_por: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.veterinarios.id", ondelete="RESTRICT"))
