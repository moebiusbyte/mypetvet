"""Regras do módulo catalogo (ADR-005).

Catálogo único da plataforma, mantido pelos administradores das clínicas (self-service).
Receita, vacinação e o Tutor usam estas funções (ou a API), nunca a tabela diretamente.
"""

import uuid

from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from app.modulos.catalogo.models import SITUACOES, TIPOS, ItemCatalogo


class DadosInvalidos(Exception):
    def __init__(self, erros: dict[str, str]):
        super().__init__("Dados inválidos")
        self.erros = erros


def criar(s: Session, form: dict[str, str]) -> ItemCatalogo:
    tipo = (form.get("tipo") or "").strip()
    nome = " ".join((form.get("nome") or "").split())   # tira espaços repetidos
    erros = {}
    if tipo not in TIPOS:
        erros["tipo"] = "Escolha o tipo."
    if not nome:
        erros["nome"] = "Informe o nome."
    elif len(nome) > 200:
        erros["nome"] = "Nome com até 200 caracteres."
    if erros:
        raise DadosInvalidos(erros)

    item = ItemCatalogo(tipo=tipo, nome=nome, situacao="ativo")
    s.add(item)
    try:
        s.commit()
    except IntegrityError:
        s.rollback()
        raise DadosInvalidos({"nome": f"Já existe {TIPOS[tipo].lower()} com esse nome no catálogo."})
    return item


def listar(s: Session, tipos: list[str] | tuple[str, ...] | None = None, situacao: str | None = None) -> list[ItemCatalogo]:
    consulta = select(ItemCatalogo).order_by(ItemCatalogo.tipo, ItemCatalogo.nome)
    if tipos:
        consulta = consulta.where(ItemCatalogo.tipo.in_(tipos))
    if situacao:
        consulta = consulta.where(ItemCatalogo.situacao == situacao)
    return list(s.scalars(consulta))


def obter(s: Session, item_id) -> ItemCatalogo | None:
    try:
        return s.get(ItemCatalogo, uuid.UUID(str(item_id)))
    except ValueError:
        return None


def obter_ativo(s: Session, item_id, tipos: tuple[str, ...]) -> ItemCatalogo | None:
    """Item ativo de um dos tipos pedidos, ou None. É a checagem usada pelos formulários."""
    item = obter(s, item_id) if item_id else None
    if item is None or item.situacao != "ativo" or item.tipo not in tipos:
        return None
    return item


def alterar_situacao(s: Session, item_id: str, situacao: str) -> ItemCatalogo | None:
    if situacao not in SITUACOES:
        raise DadosInvalidos({"situacao": "Situação inválida."})
    item = obter(s, item_id)
    if item is None:
        return None
    item.situacao = situacao
    s.commit()
    return item
