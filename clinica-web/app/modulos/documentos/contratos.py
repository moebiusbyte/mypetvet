"""Contrato JSON dos documentos da clínica, lido pelo Tutor Web (ADR-006). Campos em camelCase."""

import uuid
from datetime import date, datetime

from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel


class DocumentoResumo(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)

    id: uuid.UUID
    clinica_id: uuid.UUID
    clinica_nome: str
    tipo: str                 # exame | laudo | atestado | outro
    data: date
    descricao: str
    nome_arquivo: str
    content_type: str         # application/pdf | image/jpeg | image/png
    tamanho: int              # bytes
    criado_em: datetime
