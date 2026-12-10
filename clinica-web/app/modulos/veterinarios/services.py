"""Regras de negócio do módulo veterinarios (ADR-004, decisão 2).

Outros módulos (prontuário) usam as funções deste arquivo, nunca a tabela diretamente.
"""

import re
import uuid

from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from app.modulos.clinicas import services as clinicas
from app.modulos.veterinarios.models import SITUACOES, Veterinario


class DadosInvalidos(Exception):
    def __init__(self, erros: dict[str, str]):
        super().__init__("Dados inválidos")
        self.erros = erros


def _uuid(valor) -> uuid.UUID | None:
    try:
        return uuid.UUID(str(valor))
    except ValueError:
        return None


def criar(s: Session, clinica_id: str, form: dict[str, str]) -> Veterinario:
    nome = (form.get("nome") or "").strip()
    numero = re.sub(r"\D", "", form.get("crmv_numero") or "")
    uf = (form.get("crmv_uf") or "").strip().upper()

    erros = {}
    clinica = clinicas.obter(s, clinica_id)
    if clinica is None or clinica.situacao != "ativa":
        erros["clinica_id"] = "Escolha uma clínica ativa."
    if not nome:
        erros["nome"] = "Informe o nome."
    if not numero:
        erros["crmv_numero"] = "Informe o número do CRMV."
    elif len(numero) > 10:
        erros["crmv_numero"] = "Número do CRMV muito longo."
    if uf not in clinicas.UFS:
        erros["crmv_uf"] = "UF do CRMV inválida."
    if erros:
        raise DadosInvalidos(erros)

    vet = Veterinario(clinica_id=clinica.id, nome=nome, crmv_numero=numero, crmv_uf=uf, situacao="ativo")
    s.add(vet)
    try:
        s.commit()
    except IntegrityError:
        s.rollback()
        raise DadosInvalidos({"crmv_numero": "Este CRMV já está cadastrado nesta clínica."})
    return vet


def listar(s: Session, clinica_id: str, situacao: str | None = None) -> list[Veterinario]:
    cid = _uuid(clinica_id)
    if cid is None:
        return []
    consulta = select(Veterinario).where(Veterinario.clinica_id == cid).order_by(Veterinario.nome)
    if situacao:
        consulta = consulta.where(Veterinario.situacao == situacao)
    return list(s.scalars(consulta))


def obter(s: Session, veterinario_id) -> Veterinario | None:
    vid = _uuid(veterinario_id)
    return s.get(Veterinario, vid) if vid else None


def obter_ativo_da_clinica(s: Session, veterinario_id, clinica_id) -> Veterinario | None:
    """Usado pelo prontuário: só um veterinário ativo da própria clínica pode assinar."""
    vet = obter(s, veterinario_id)
    if vet is None or vet.situacao != "ativo" or str(vet.clinica_id) != str(clinica_id):
        return None
    return vet


def alterar_situacao(s: Session, veterinario_id: str, situacao: str) -> Veterinario | None:
    if situacao not in SITUACOES:
        raise DadosInvalidos({"situacao": "Situação inválida."})
    vet = obter(s, veterinario_id)
    if vet is None:
        return None
    vet.situacao = situacao
    s.commit()
    return vet
