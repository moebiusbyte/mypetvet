"""Contrato JSON do histórico clínico, lido pelo Tutor Web (ADR-004, decisão 1). Campos em camelCase."""

import uuid
from datetime import date, datetime
from decimal import Decimal
from typing import Annotated

from pydantic import BaseModel, ConfigDict, PlainSerializer
from pydantic.alias_generators import to_camel

# Decimal sai como número no JSON (o padrão do pydantic seria texto, ex.: "23.50").
Numero = Annotated[Decimal, PlainSerializer(float, return_type=float, when_used="json")]


class _Base(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


class ItemReceita(_Base):
    medicamento: str
    dose: str
    via: str | None
    frequencia: str
    duracao: str | None
    observacoes: str | None


class Receita(_Base):
    emitida_em: datetime
    versao: int
    itens: list[ItemReceita]


class AtendimentoHistorico(_Base):
    id: uuid.UUID
    data: date
    clinica_id: uuid.UUID
    clinica_nome: str
    veterinario_nome: str
    veterinario_crmv: str
    motivo: str
    anamnese: str | None
    peso_kg: Numero | None
    temperatura_c: Numero | None
    diagnostico: str | None
    conduta: str | None
    versao: int                 # maior que 1: o atendimento foi editado
    atualizado_em: datetime
    receita: Receita | None
