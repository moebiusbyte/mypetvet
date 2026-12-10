"""Model do módulo veterinarios: a tabela clinica.veterinarios (ADR-004, decisão 2)."""

import uuid
from datetime import datetime

from sqlalchemy import CheckConstraint, DateTime, ForeignKey, String, UniqueConstraint, func
from sqlalchemy.orm import Mapped, mapped_column

from app.core.db import Base

SITUACOES = ("ativo", "inativo")


class Veterinario(Base):
    __tablename__ = "veterinarios"
    __table_args__ = (
        CheckConstraint("situacao IN ('ativo', 'inativo')", name="ck_veterinarios_situacao"),
        # O mesmo veterinário pode atuar em mais de uma clínica (em aberto no Notion),
        # então o CRMV é único dentro da clínica, não na plataforma.
        UniqueConstraint("clinica_id", "crmv_uf", "crmv_numero", name="uq_veterinarios_clinica_crmv"),
    )

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    # Mesma aplicação e mesmo schema: a FK garante que a clínica existe (ADR-001, decisão 4).
    clinica_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.clinicas.id", ondelete="RESTRICT"), index=True)
    nome: Mapped[str] = mapped_column(String(150))
    crmv_numero: Mapped[str] = mapped_column(String(10))   # só dígitos
    crmv_uf: Mapped[str] = mapped_column(String(2))
    # Inativo some do combo de novos atendimentos, mas continua como autor dos antigos.
    situacao: Mapped[str] = mapped_column(String(10), default="ativo")
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())

    @property
    def crmv(self) -> str:
        return f"CRMV-{self.crmv_uf} {self.crmv_numero}"

    @property
    def rotulo(self) -> str:
        return f"{self.nome} · {self.crmv}"
