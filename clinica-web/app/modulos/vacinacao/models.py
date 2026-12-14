"""Models do módulo vacinacao (ADR-005).

As vacinas aplicadas pela clínica ficam dentro do atendimento, como a receita, e são
assinadas pelo veterinário do atendimento. Na edição, a lista anterior vai para
vacinacoes_versoes (mesma regra do ADR-004, decisão 4).
"""

import uuid
from datetime import date, datetime

from sqlalchemy import Date, DateTime, ForeignKey, Integer, String, UniqueConstraint, func
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column, relationship

from app.core.db import Base


class Vacinacao(Base):
    """As vacinas de um atendimento (no máximo uma vacinação por atendimento)."""

    __tablename__ = "vacinacoes"

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    atendimento_id: Mapped[uuid.UUID] = mapped_column(
        ForeignKey("clinica.atendimentos.id", ondelete="RESTRICT"), unique=True)
    versao: Mapped[int] = mapped_column(Integer, default=1)
    criada_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    atualizada_em: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), server_default=func.now(), onupdate=func.now())

    vacinas: Mapped[list["VacinaAplicada"]] = relationship(
        order_by="VacinaAplicada.ordem", cascade="all, delete-orphan", lazy="selectin")


class VacinaAplicada(Base):
    __tablename__ = "vacinas_aplicadas"

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    vacinacao_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.vacinacoes.id", ondelete="CASCADE"), index=True)
    ordem: Mapped[int] = mapped_column(Integer)
    catalogo_item_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.catalogo_itens.id", ondelete="RESTRICT"))
    vacina: Mapped[str] = mapped_column(String(200))        # nome como era na aplicação
    lote: Mapped[str | None] = mapped_column(String(50))
    proxima_dose: Mapped[date | None] = mapped_column(Date)  # só informativa: sem lembrete no MVP


class VacinacaoVersao(Base):
    """Vacinas como estavam antes de uma edição. Só recebe inserções."""

    __tablename__ = "vacinacoes_versoes"
    __table_args__ = (UniqueConstraint("vacinacao_id", "versao", name="uq_vacinacoes_versoes"),)

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    vacinacao_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.vacinacoes.id", ondelete="RESTRICT"), index=True)
    versao: Mapped[int] = mapped_column(Integer)
    vacinas: Mapped[list] = mapped_column(JSONB)
    substituida_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    substituida_por: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.veterinarios.id", ondelete="RESTRICT"))
