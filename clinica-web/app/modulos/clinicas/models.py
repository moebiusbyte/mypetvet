"""Model do módulo clinicas: a tabela clinica.clinicas (ADR-002)."""

import uuid
from datetime import datetime

from sqlalchemy import CheckConstraint, DateTime, String, func
from sqlalchemy.orm import Mapped, mapped_column

from app.core.db import Base

SITUACOES = ("ativa", "inativa")


class Clinica(Base):
    __tablename__ = "clinicas"
    __table_args__ = (
        CheckConstraint("situacao IN ('ativa', 'inativa')", name="ck_clinicas_situacao"),
        CheckConstraint("telefone IS NOT NULL OR email IS NOT NULL", name="ck_clinicas_contato"),
    )

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)

    # Identificação
    nome_fantasia: Mapped[str] = mapped_column(String(150))
    razao_social: Mapped[str | None] = mapped_column(String(200))
    cnpj: Mapped[str] = mapped_column(String(14), unique=True)  # só letras/dígitos, maiúsculo

    # Contato (pelo menos um dos dois)
    telefone: Mapped[str | None] = mapped_column(String(20))
    email: Mapped[str | None] = mapped_column(String(200))

    # Endereço
    cep: Mapped[str | None] = mapped_column(String(8))
    logradouro: Mapped[str | None] = mapped_column(String(200))
    numero: Mapped[str | None] = mapped_column(String(20))
    bairro: Mapped[str | None] = mapped_column(String(100))
    cidade: Mapped[str] = mapped_column(String(100))
    uf: Mapped[str] = mapped_column(String(2))

    # Situação: inativa some do combo do Tutor, mas o registro é mantido.
    situacao: Mapped[str] = mapped_column(String(10), default="ativa")

    criada_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    atualizada_em: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), server_default=func.now(), onupdate=func.now())
