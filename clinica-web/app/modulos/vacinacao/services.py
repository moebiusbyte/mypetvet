"""Regras do módulo vacinacao (ADR-005).

Quem chama é o prontuário: as funções que gravam NÃO fazem commit, para que
atendimento, receita e vacinas sejam salvos juntos, numa única transação.
"""

import uuid
from datetime import date

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.modulos.catalogo import services as catalogo
from app.modulos.vacinacao.models import VacinaAplicada, Vacinacao, VacinacaoVersao

CAMPOS_FORM = ("catalogo_item_id", "lote", "proxima_dose")
CAMPOS_ITEM = ("catalogo_item_id", "vacina", "lote", "proxima_dose")
LINHAS_EM_BRANCO = 1


class VacinacaoSemItens(Exception):
    """Uma vacinação registrada não pode ficar sem vacinas."""


def opcoes(s: Session):
    return catalogo.listar(s, tipos=("vacina",), situacao="ativo")


def ler_itens(s: Session, form: dict[str, str], data_atendimento: date | None) -> tuple[list[dict], dict[str, str]]:
    """Lê os campos vacinas-{i}-{campo}. Linhas vazias são ignoradas.

    Devolve (itens, erros), com datas e IDs como texto (o mesmo formato guardado nas versões).
    """
    indices = sorted({int(k.split("-")[1]) for k in form if k.startswith("vacinas-") and k.split("-")[1].isdigit()})
    itens, erros = [], {}
    for i in indices:
        item = {c: (form.get(f"vacinas-{i}-{c}") or "").strip() or None for c in CAMPOS_FORM}
        if not any(item.values()):
            continue
        vacina = catalogo.obter_ativo(s, item["catalogo_item_id"], ("vacina",))
        if vacina is None:
            erros[f"vacinas-{i}-catalogo_item_id"] = "Escolha uma vacina do catálogo."
        if item["proxima_dose"]:
            try:
                proxima = date.fromisoformat(item["proxima_dose"])
                if data_atendimento and proxima <= data_atendimento:
                    erros[f"vacinas-{i}-proxima_dose"] = "A próxima dose deve ser depois do atendimento."
            except ValueError:
                erros[f"vacinas-{i}-proxima_dose"] = "Data inválida."
        item["vacina"] = vacina.nome if vacina else None
        itens.append({c: item[c] for c in CAMPOS_ITEM})
    return itens, erros


def linhas_do_formulario(itens: list[dict]) -> list[dict]:
    return list(itens) + [{} for _ in range(LINHAS_EM_BRANCO)]


def itens_como_dicts(vacinacao: Vacinacao | None) -> list[dict]:
    if vacinacao is None:
        return []
    return [{"catalogo_item_id": str(v.catalogo_item_id), "vacina": v.vacina, "lote": v.lote,
             "proxima_dose": v.proxima_dose.isoformat() if v.proxima_dose else None} for v in vacinacao.vacinas]


def _novas(itens: list[dict]) -> list[VacinaAplicada]:
    return [VacinaAplicada(ordem=n, catalogo_item_id=uuid.UUID(i["catalogo_item_id"]), vacina=i["vacina"],
                           lote=i["lote"], proxima_dose=date.fromisoformat(i["proxima_dose"]) if i["proxima_dose"] else None)
            for n, i in enumerate(itens, start=1)]


def registrar(s: Session, atendimento_id: uuid.UUID, itens: list[dict]) -> Vacinacao | None:
    """Cria a vacinação do atendimento (se houver vacinas). Sem commit."""
    if not itens:
        return None
    vacinacao = Vacinacao(atendimento_id=atendimento_id, versao=1, vacinas=_novas(itens))
    s.add(vacinacao)
    return vacinacao


def do_atendimento(s: Session, atendimento_id: uuid.UUID) -> Vacinacao | None:
    return s.scalar(select(Vacinacao).where(Vacinacao.atendimento_id == atendimento_id))


def dos_atendimentos(s: Session, atendimento_ids: list[uuid.UUID]) -> dict[uuid.UUID, Vacinacao]:
    if not atendimento_ids:
        return {}
    vacinacoes = s.scalars(select(Vacinacao).where(Vacinacao.atendimento_id.in_(atendimento_ids)))
    return {v.atendimento_id: v for v in vacinacoes}


def atualizar(s: Session, atendimento_id: uuid.UUID, itens: list[dict], editor_id: uuid.UUID) -> bool:
    """Aplica a edição, guardando a lista anterior. Sem commit. Devolve True se algo mudou."""
    vacinacao = do_atendimento(s, atendimento_id)
    if vacinacao is None:
        return registrar(s, atendimento_id, itens) is not None
    anteriores = itens_como_dicts(vacinacao)
    if anteriores == itens:
        return False
    if not itens:
        raise VacinacaoSemItens()
    s.add(VacinacaoVersao(vacinacao_id=vacinacao.id, versao=vacinacao.versao, vacinas=anteriores,
                          substituida_por=editor_id))
    vacinacao.vacinas = _novas(itens)
    vacinacao.versao += 1
    return True


def versoes(s: Session, vacinacao_id: uuid.UUID) -> list[VacinacaoVersao]:
    return list(s.scalars(select(VacinacaoVersao).where(VacinacaoVersao.vacinacao_id == vacinacao_id)
                          .order_by(VacinacaoVersao.versao.desc())))
