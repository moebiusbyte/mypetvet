"""Regras de negócio do módulo clinicas (ADR-002).

Outros módulos usam as funções deste arquivo, nunca a tabela diretamente.
"""

import re
import uuid

from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from app.modulos.clinicas.models import SITUACOES, Clinica

UFS = {
    "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
    "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO",
}
CAMPOS = (
    "nome_fantasia", "razao_social", "cnpj", "telefone", "email",
    "cep", "logradouro", "numero", "bairro", "cidade", "uf",
)


class DadosInvalidos(Exception):
    """Erros de validação por campo, para a tela mostrar ao lado de cada input."""

    def __init__(self, erros: dict[str, str]):
        super().__init__("Dados inválidos")
        self.erros = erros


# ---------- validações ----------

def cnpj_valido(cnpj: str) -> bool:
    """CNPJ numérico ou alfanumérico (formato da Receita a partir de 2026).

    Os 12 primeiros caracteres podem ser 0-9 ou A-Z; os 2 últimos são dígitos
    verificadores. Cada caractere vale (código ASCII - 48), então '0'..'9' = 0..9 e 'A' = 17.
    """
    if not re.fullmatch(r"[0-9A-Z]{12}[0-9]{2}", cnpj) or len(set(cnpj)) == 1:
        return False

    def dv(base: str) -> int:
        pesos = range(len(base) - 7, 1, -1)  # 5..2 ou 6..2, depois recomeça em 9..2
        pesos = list(pesos) + list(range(9, 1, -1))
        soma = sum((ord(c) - 48) * p for c, p in zip(base, pesos))
        resto = soma % 11
        return 0 if resto < 2 else 11 - resto

    d1 = dv(cnpj[:12])
    d2 = dv(cnpj[:12] + str(d1))
    return cnpj[12:] == f"{d1}{d2}"


def _limpo(valor: str | None) -> str | None:
    valor = (valor or "").strip()
    return valor or None


def validar(form: dict[str, str]) -> dict[str, str | None]:
    """Normaliza o formulário e devolve os dados prontos para gravar, ou levanta DadosInvalidos."""
    d = {c: _limpo(form.get(c)) for c in CAMPOS}
    erros: dict[str, str] = {}

    if d["cnpj"]:
        d["cnpj"] = re.sub(r"[^0-9A-Za-z]", "", d["cnpj"]).upper()
    if d["telefone"]:
        d["telefone"] = re.sub(r"\D", "", d["telefone"])
    if d["cep"]:
        d["cep"] = re.sub(r"\D", "", d["cep"])
    if d["uf"]:
        d["uf"] = d["uf"].upper()
    if d["email"]:
        d["email"] = d["email"].lower()

    if not d["nome_fantasia"]:
        erros["nome_fantasia"] = "Informe o nome fantasia."
    if not d["cnpj"]:
        erros["cnpj"] = "Informe o CNPJ."
    elif not cnpj_valido(d["cnpj"]):
        erros["cnpj"] = "CNPJ inválido."
    if not d["telefone"] and not d["email"]:
        erros["telefone"] = "Informe telefone ou e-mail."
    if d["telefone"] and not 10 <= len(d["telefone"]) <= 11:
        erros["telefone"] = "Telefone com DDD: 10 ou 11 dígitos."
    if d["email"] and not re.fullmatch(r"[^@\s]+@[^@\s]+\.[^@\s]+", d["email"]):
        erros["email"] = "E-mail inválido."
    if d["cep"] and len(d["cep"]) != 8:
        erros["cep"] = "CEP com 8 dígitos."
    if not d["cidade"]:
        erros["cidade"] = "Informe a cidade."
    if not d["uf"]:
        erros["uf"] = "Informe a UF."
    elif d["uf"] not in UFS:
        erros["uf"] = "UF inválida."

    if erros:
        raise DadosInvalidos(erros)
    return d


# ---------- operações ----------

def criar(s: Session, form: dict[str, str]) -> Clinica:
    dados = validar(form)
    clinica = Clinica(**dados, situacao="ativa")
    s.add(clinica)
    try:
        s.commit()
    except IntegrityError:
        # O índice único do banco é a garantia final, mesmo com dois cadastros simultâneos.
        s.rollback()
        raise DadosInvalidos({"cnpj": "Já existe uma clínica com esse CNPJ."})
    return clinica


def listar(s: Session, situacao: str | None = None) -> list[Clinica]:
    consulta = select(Clinica).order_by(Clinica.nome_fantasia)
    if situacao:
        consulta = consulta.where(Clinica.situacao == situacao)
    return list(s.scalars(consulta))


def obter(s: Session, clinica_id: str | uuid.UUID) -> Clinica | None:
    try:
        return s.get(Clinica, uuid.UUID(str(clinica_id)))
    except ValueError:
        return None


def alterar_situacao(s: Session, clinica_id: str, situacao: str) -> Clinica | None:
    if situacao not in SITUACOES:
        raise DadosInvalidos({"situacao": "Situação inválida."})
    clinica = obter(s, clinica_id)
    if clinica is None:
        return None
    clinica.situacao = situacao
    s.commit()
    return clinica
