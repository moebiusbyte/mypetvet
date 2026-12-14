"""Contrato JSON do catálogo, lido pelo Tutor Web (ADR-005). Campos em camelCase."""

import uuid

from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel


class ItemCatalogoResumo(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True, from_attributes=True)

    id: uuid.UUID
    tipo: str          # vacina | vermifugo | medicamento
    nome: str
    situacao: str      # ativo | inativo
