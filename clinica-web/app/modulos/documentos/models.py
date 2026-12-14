"""Models do módulo documentos: exames, laudos e atestados enviados pela clínica (ADR-006).

O arquivo fica no próprio PostgreSQL (decisão 3), numa tabela separada: as listas leem só
`documentos`, e o conteúdo só é carregado no download.
"""

import uuid
from datetime import date, datetime

from sqlalchemy import CheckConstraint, Date, DateTime, ForeignKey, Integer, LargeBinary, String, func
from sqlalchemy.orm import Mapped, mapped_column

from app.core.db import Base

TIPOS = {"exame": "Exame", "laudo": "Laudo", "atestado": "Atestado", "outro": "Outro"}


class Documento(Base):
    __tablename__ = "documentos"
    __table_args__ = (
        CheckConstraint("tipo IN ('exame', 'laudo', 'atestado', 'outro')", name="ck_documentos_tipo"),
        CheckConstraint("content_type IN ('application/pdf', 'image/jpeg', 'image/png')",
                        name="ck_documentos_content_type"),
    )

    id: Mapped[uuid.UUID] = mapped_column(primary_key=True, default=uuid.uuid4)
    pet_id: Mapped[uuid.UUID] = mapped_column(index=True)          # pertence ao Cadastro Animal: sem FK
    clinica_id: Mapped[uuid.UUID] = mapped_column(ForeignKey("clinica.clinicas.id", ondelete="RESTRICT"))
    tipo: Mapped[str] = mapped_column(String(10))
    data: Mapped[date] = mapped_column(Date)
    descricao: Mapped[str] = mapped_column(String(300))
    nome_arquivo: Mapped[str] = mapped_column(String(200))
    content_type: Mapped[str] = mapped_column(String(30))         # conferido pelo conteúdo, não pela extensão
    tamanho: Mapped[int] = mapped_column(Integer)
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
    # Remover não apaga: o documento e o arquivo ficam guardados e somem das listas.
    removido_em: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))

    @property
    def tipo_rotulo(self) -> str:
        return TIPOS[self.tipo]


class DocumentoArquivo(Base):
    __tablename__ = "documentos_arquivos"

    documento_id: Mapped[uuid.UUID] = mapped_column(
        ForeignKey("clinica.documentos.id", ondelete="RESTRICT"), primary_key=True)
    conteudo: Mapped[bytes] = mapped_column(LargeBinary)
