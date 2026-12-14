"""Model do módulo catalogo: vacinas, vermífugos e medicamentos da plataforma (ADR-005)."""

import uuid
from datetime import datetime

from sqlalchemy import CheckConstraint, DateTime, Index, String, func, text
from sqlalchemy.orm import Mapped, mapped_column

from app.core.db import Base

TIPOS = {"vacina": "Vacina", "vermifugo": "Vermífugo", "medicamento": "Medicamento"}
SITUACOES = ("ativo", "inativo")


class ItemCatalogo(Base):
    __tablename__ = "catalogo_itens"
    __table_args__ = (
        CheckConstraint("tipo IN ('vacina', 'vermifugo', 'medicamento')", name="ck_catalogo_tipo"),
        CheckConstraint("situacao IN ('ativo', 'inativo')", name="ck_catalogo_situacao"),
        # "Antirrábica" e "antirrábica" são o mesmo item dentro do tipo.
        Index("uq_catalogo_tipo_nome", "tipo", text("lower(nome)"), unique=True),
    )

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    tipo: Mapped[str] = mapped_column(String(15))
    nome: Mapped[str] = mapped_column(String(200))
    # Inativo some dos combos, mas continua nos registros antigos.
    situacao: Mapped[str] = mapped_column(String(10), default="ativo")
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())

    @property
    def tipo_rotulo(self) -> str:
        return TIPOS[self.tipo]
