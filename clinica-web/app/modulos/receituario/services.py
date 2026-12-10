"""Regras do módulo receituario (ADR-004).

Quem chama é o prontuário: as funções que gravam NÃO fazem commit, para que
atendimento e receita sejam salvos juntos, numa única transação.
"""

import uuid

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.modulos.receituario.models import ItemReceita, Receita, ReceitaVersao

CAMPOS_ITEM = ("medicamento", "dose", "via", "frequencia", "duracao", "observacoes")
OBRIGATORIOS = {"medicamento": "Informe o medicamento.", "dose": "Informe a dose.",
                "frequencia": "Informe a frequência."}
LINHAS_EM_BRANCO = 2   # linhas vazias extras no formulário, para acrescentar itens


class ReceitaSemItens(Exception):
    """Uma receita emitida não pode ficar sem itens (anular receita fica no backlog)."""


def ler_itens(form: dict[str, str]) -> tuple[list[dict], dict[str, str]]:
    """Lê os campos itens-{i}-{campo} do formulário. Linhas totalmente vazias são ignoradas.

    Devolve (itens, erros). Os erros usam a chave do campo, ex.: "itens-0-dose".
    """
    indices = sorted({int(k.split("-")[1]) for k in form if k.startswith("itens-") and k.split("-")[1].isdigit()})
    itens, erros = [], {}
    for i in indices:
        item = {c: (form.get(f"itens-{i}-{c}") or "").strip() or None for c in CAMPOS_ITEM}
        if not any(item.values()):
            continue
        for campo, msg in OBRIGATORIOS.items():
            if not item[campo]:
                erros[f"itens-{i}-{campo}"] = msg
        itens.append(item)
    return itens, erros


def linhas_do_formulario(itens: list[dict]) -> list[dict]:
    """Itens existentes mais algumas linhas em branco, para a tela."""
    return list(itens) + [{} for _ in range(LINHAS_EM_BRANCO + (1 if not itens else 0))]


def itens_como_dicts(receita: Receita | None) -> list[dict]:
    if receita is None:
        return []
    return [{c: getattr(i, c) for c in CAMPOS_ITEM} for i in receita.itens]


def _novos_itens(itens: list[dict]) -> list[ItemReceita]:
    return [ItemReceita(ordem=n, **item) for n, item in enumerate(itens, start=1)]


def emitir(s: Session, atendimento_id: uuid.UUID, itens: list[dict]) -> Receita | None:
    """Cria a receita do atendimento (se houver itens). Sem commit."""
    if not itens:
        return None
    receita = Receita(atendimento_id=atendimento_id, versao=1, itens=_novos_itens(itens))
    s.add(receita)
    return receita


def do_atendimento(s: Session, atendimento_id: uuid.UUID) -> Receita | None:
    return s.scalar(select(Receita).where(Receita.atendimento_id == atendimento_id))


def dos_atendimentos(s: Session, atendimento_ids: list[uuid.UUID]) -> dict[uuid.UUID, Receita]:
    if not atendimento_ids:
        return {}
    receitas = s.scalars(select(Receita).where(Receita.atendimento_id.in_(atendimento_ids)))
    return {r.atendimento_id: r for r in receitas}


def atualizar(s: Session, atendimento_id: uuid.UUID, itens: list[dict], editor_id: uuid.UUID) -> bool:
    """Aplica a edição dos itens, guardando a versão anterior. Sem commit.

    Devolve True se algo mudou. Sem receita antes e com itens agora: emite a receita.
    """
    receita = do_atendimento(s, atendimento_id)
    if receita is None:
        return emitir(s, atendimento_id, itens) is not None
    anteriores = itens_como_dicts(receita)
    if anteriores == itens:
        return False
    if not itens:
        raise ReceitaSemItens()
    s.add(ReceitaVersao(receita_id=receita.id, versao=receita.versao, itens=anteriores, substituida_por=editor_id))
    receita.itens = _novos_itens(itens)
    receita.versao += 1
    return True


def versoes(s: Session, receita_id: uuid.UUID) -> list[ReceitaVersao]:
    return list(s.scalars(select(ReceitaVersao).where(ReceitaVersao.receita_id == receita_id)
                          .order_by(ReceitaVersao.versao.desc())))
