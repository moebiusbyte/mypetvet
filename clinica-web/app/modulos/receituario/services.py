"""Regras do módulo receituario (ADR-004).

Quem chama é o prontuário: as funções que gravam NÃO fazem commit, para que
atendimento e receita sejam salvos juntos, numa única transação.
"""

import uuid

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.modulos.catalogo import services as catalogo
from app.modulos.receituario.models import ItemReceita, Receita, ReceitaVersao

# Campos digitados no formulário; "medicamento" vem do catálogo (ADR-005).
CAMPOS_FORM = ("catalogo_item_id", "dose", "via", "frequencia", "duracao", "observacoes")
CAMPOS_ITEM = ("catalogo_item_id", "medicamento", "dose", "via", "frequencia", "duracao", "observacoes")
TIPOS_PRESCREVIVEIS = ("medicamento", "vermifugo")
OBRIGATORIOS = {"dose": "Informe a dose.", "frequencia": "Informe a frequência."}
LINHAS_EM_BRANCO = 2   # linhas vazias extras no formulário, para acrescentar itens


class ReceitaSemItens(Exception):
    """Uma receita emitida não pode ficar sem itens (anular receita fica no backlog)."""


def opcoes(s: Session):
    """Medicamentos e vermífugos ativos do catálogo, para o combo de cada item."""
    return catalogo.listar(s, tipos=TIPOS_PRESCREVIVEIS, situacao="ativo")


def ler_itens(s: Session, form: dict[str, str]) -> tuple[list[dict], dict[str, str]]:
    """Lê os campos itens-{i}-{campo} do formulário. Linhas totalmente vazias são ignoradas.

    O medicamento precisa ser um item ativo do catálogo (ADR-005, decisão 6).
    Devolve (itens, erros). Os erros usam a chave do campo, ex.: "itens-0-dose".
    """
    indices = sorted({int(k.split("-")[1]) for k in form if k.startswith("itens-") and k.split("-")[1].isdigit()})
    itens, erros = [], {}
    for i in indices:
        item = {c: (form.get(f"itens-{i}-{c}") or "").strip() or None for c in CAMPOS_FORM}
        if not any(item.values()):
            continue
        do_catalogo = catalogo.obter_ativo(s, item["catalogo_item_id"], TIPOS_PRESCREVIVEIS)
        if do_catalogo is None:
            erros[f"itens-{i}-catalogo_item_id"] = "Escolha um medicamento ou vermífugo do catálogo."
        for campo, msg in OBRIGATORIOS.items():
            if not item[campo]:
                erros[f"itens-{i}-{campo}"] = msg
        item["medicamento"] = do_catalogo.nome if do_catalogo else None
        itens.append({c: item[c] for c in CAMPOS_ITEM})
    return itens, erros


def linhas_do_formulario(itens: list[dict]) -> list[dict]:
    """Itens existentes mais algumas linhas em branco, para a tela."""
    return list(itens) + [{} for _ in range(LINHAS_EM_BRANCO + (1 if not itens else 0))]


def itens_como_dicts(receita: Receita | None) -> list[dict]:
    if receita is None:
        return []
    # catalogo_item_id como texto, para comparar com o formulário e guardar em JSON.
    return [{c: (str(v) if c == "catalogo_item_id" and v is not None else v)
             for c in CAMPOS_ITEM for v in [getattr(i, c)]} for i in receita.itens]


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
