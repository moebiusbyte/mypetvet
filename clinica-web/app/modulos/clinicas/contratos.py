"""Contratos JSON da API de clínicas, lidos pelo Tutor Web e pelo Cadastro Animal.

Campos em camelCase, no mesmo estilo da API do Cadastro Animal.
"""

import uuid

from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel


class ClinicaResumo(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True, from_attributes=True)

    id: uuid.UUID
    nome_fantasia: str
    cidade: str
    uf: str
    situacao: str
