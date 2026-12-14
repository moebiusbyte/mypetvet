"""Regras do módulo prontuario (ADR-004).

- Só registra ou edita atendimento quem tem acesso ao pet no Cadastro Animal.
- A clínica autorizada vê o histórico consolidado, de todas as clínicas.
- Só a clínica autora edita; cada edição guarda a versão anterior.
- Atendimento, receita e vacinas são gravados juntos, numa única transação (ADR-005).
"""

import uuid
from dataclasses import dataclass, field
from datetime import date
from decimal import Decimal, InvalidOperation

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.integracoes.cadastro_animal import client
from app.modulos.cadastro import services as cadastro
from app.modulos.clinicas import services as clinicas
from app.modulos.prontuario.models import Atendimento, AtendimentoVersao
from app.modulos.receituario import services as receituario
from app.modulos.vacinacao import services as vacinacao
from app.modulos.veterinarios import services as veterinarios

CAMPOS = ("data", "motivo", "anamnese", "peso_kg", "temperatura_c", "diagnostico", "conduta")
ROTULOS = {"data": "data", "motivo": "motivo", "anamnese": "anamnese", "peso_kg": "peso",
           "temperatura_c": "temperatura", "diagnostico": "diagnóstico", "conduta": "conduta"}


@dataclass
class Resultado:
    atendimento: Atendimento | None = None
    erros: dict[str, str] = field(default_factory=dict)   # por campo do formulário
    erro: str | None = None                               # geral
    nao_encontrado: bool = False


class SemAcesso(Exception):
    """O ator não pode ver o histórico deste pet (ou o pet não existe)."""


# ---------- validação ----------

def _decimal(texto: str | None, minimo: Decimal, maximo: Decimal) -> Decimal | None:
    texto = (texto or "").strip().replace(",", ".")
    if not texto:
        return None
    valor = Decimal(texto)          # InvalidOperation se não for número
    if not minimo < valor < maximo:
        raise ValueError
    return valor


def validar(form: dict[str, str]) -> tuple[dict, dict[str, str]]:
    d = {c: (form.get(c) or "").strip() or None for c in CAMPOS}
    erros = {}
    try:
        d["data"] = date.fromisoformat(d["data"]) if d["data"] else None
        if d["data"] is None:
            erros["data"] = "Informe a data do atendimento."
        elif d["data"] > date.today():
            erros["data"] = "Data no futuro."
    except ValueError:
        erros["data"] = "Data inválida."
    if not d["motivo"]:
        erros["motivo"] = "Informe o motivo."
    elif len(d["motivo"]) > 300:
        erros["motivo"] = "Motivo com até 300 caracteres."
    try:
        d["peso_kg"] = _decimal(d["peso_kg"], Decimal(0), Decimal(1000))
    except (InvalidOperation, ValueError):
        erros["peso_kg"] = "Peso em kg, maior que 0 (ex.: 23,5)."
    try:
        d["temperatura_c"] = _decimal(d["temperatura_c"], Decimal(30), Decimal(45))
    except (InvalidOperation, ValueError):
        erros["temperatura_c"] = "Temperatura em °C, entre 30 e 45 (ex.: 38,5)."
    return d, erros


def _foto(at: Atendimento) -> dict:
    """Os campos clínicos em JSON, para guardar como versão anterior."""
    return {c: (str(v) if v is not None and not isinstance(v, str) else v)
            for c in CAMPOS for v in [getattr(at, c)]}


def _pet_id(texto) -> uuid.UUID | None:
    try:
        return uuid.UUID(str(texto).strip())
    except ValueError:
        return None


# ---------- consulta ----------

async def pet_para_atender(s: Session, clinica_id: str, pet_id: str) -> cadastro.ResultadoConsulta:
    """Confere no Cadastro Animal se a clínica pode atender o pet (usa o service público do cadastro)."""
    return await cadastro.consultar_pet(s, pet_id, clinica_id)


def historico(s: Session, pet_id: uuid.UUID) -> list[Atendimento]:
    """Histórico consolidado do pet, de todas as clínicas, do mais recente para o mais antigo."""
    return list(s.scalars(select(Atendimento).where(Atendimento.pet_id == pet_id)
                          .order_by(Atendimento.data.desc(), Atendimento.criado_em.desc())))


def obter(s: Session, atendimento_id) -> Atendimento | None:
    aid = _pet_id(atendimento_id)
    return s.get(Atendimento, aid) if aid else None


def linha_do_tempo(s: Session, at: Atendimento) -> list[dict]:
    """Versões anteriores do atendimento, cada uma com os campos que mudaram na edição seguinte."""
    versoes = list(s.scalars(select(AtendimentoVersao).where(AtendimentoVersao.atendimento_id == at.id)
                             .order_by(AtendimentoVersao.versao)))
    estados = [v.dados for v in versoes] + [_foto(at)]
    linhas = []
    for n, v in enumerate(versoes):
        alterados = [ROTULOS[c] for c in CAMPOS if estados[n].get(c) != estados[n + 1].get(c)]
        linhas.append({"versao": v.versao, "dados": v.dados, "em": v.substituida_em,
                       "por": veterinarios.obter(s, v.substituida_por), "alterados": alterados})
    return list(reversed(linhas))


# ---------- gravação ----------

def _validar_tudo(s: Session, clinica_id: str, form: dict, campo_vet: str):
    dados, erros = validar(form)
    itens, erros_itens = receituario.ler_itens(s, form)
    erros.update(erros_itens)
    vacinas, erros_vacinas = vacinacao.ler_itens(s, form, dados["data"] if "data" not in erros else None)
    erros.update(erros_vacinas)
    vet = veterinarios.obter_ativo_da_clinica(s, form.get(campo_vet), clinica_id)
    if vet is None:
        erros[campo_vet] = "Escolha um veterinário ativo desta clínica."
    return dados, itens, vacinas, vet, erros


async def registrar(s: Session, clinica_id: str, pet_id: str, form: dict) -> Resultado:
    acesso = await pet_para_atender(s, clinica_id, pet_id)
    if acesso.erro:
        return Resultado(erro=acesso.erro)
    dados, itens, vacinas, vet, erros = _validar_tudo(s, clinica_id, form, "veterinario_id")
    if erros:
        return Resultado(erros=erros)

    at = Atendimento(id=uuid.uuid4(), pet_id=acesso.pet.id, clinica_id=uuid.UUID(clinica_id),
                     veterinario_id=vet.id, versao=1, **dados)
    s.add(at)
    s.flush()                              # o atendimento precisa existir antes da receita (FK)
    receituario.emitir(s, at.id, itens)
    vacinacao.registrar(s, at.id, vacinas)
    s.commit()                             # atendimento + receita + vacinas juntos
    return Resultado(atendimento=at)


async def editar(s: Session, atendimento_id: str, clinica_id: str, form: dict) -> Resultado:
    at = obter(s, atendimento_id)
    if at is None:
        return Resultado(nao_encontrado=True)
    if str(at.clinica_id) != clinica_id:
        return Resultado(atendimento=at, erro="Só a clínica que registrou o atendimento pode editá-lo.")
    acesso = await pet_para_atender(s, clinica_id, str(at.pet_id))
    if acesso.erro:
        return Resultado(atendimento=at, erro=acesso.erro)
    dados, itens, vacinas, editor, erros = _validar_tudo(s, clinica_id, form, "editor_id")
    if erros:
        return Resultado(atendimento=at, erros=erros)

    # Trava a linha até o commit: duas edições ao mesmo tempo não se sobrepõem.
    s.refresh(at, with_for_update=True)
    receita = receituario.do_atendimento(s, at.id)
    vacinas_atuais = vacinacao.do_atendimento(s, at.id)
    versao_form = (form.get("versao"), form.get("receita_versao"), form.get("vacinacao_versao"))
    versao_atual = (str(at.versao), str(receita.versao if receita else 0),
                    str(vacinas_atuais.versao if vacinas_atuais else 0))
    if versao_form != versao_atual:
        s.rollback()
        return Resultado(atendimento=at, erro="Este atendimento foi alterado por outra pessoa enquanto você editava. "
                                              "Abra de novo para ver a versão atual.")

    mudou_atendimento = any(getattr(at, c) != dados[c] for c in CAMPOS)
    if mudou_atendimento:
        s.add(AtendimentoVersao(atendimento_id=at.id, versao=at.versao, dados=_foto(at), substituida_por=editor.id))
        for c in CAMPOS:
            setattr(at, c, dados[c])
        at.versao += 1
    try:
        mudou_receita = receituario.atualizar(s, at.id, itens, editor.id)
    except receituario.ReceitaSemItens:
        s.rollback()
        return Resultado(atendimento=at, erros={"itens-0-catalogo_item_id": "A receita precisa de ao menos um item."})

    try:
        mudou_vacinas = vacinacao.atualizar(s, at.id, vacinas, editor.id)
    except vacinacao.VacinacaoSemItens:
        s.rollback()
        return Resultado(atendimento=at, erros={"vacinas-0-catalogo_item_id": "Mantenha ao menos uma vacina."})

    if not (mudou_atendimento or mudou_receita or mudou_vacinas):
        s.rollback()
        return Resultado(atendimento=at, erro="Nada foi alterado.")
    s.commit()
    return Resultado(atendimento=at)


# ---------- leitura pela API (Tutor Web) ----------

async def historico_para_ator(s: Session, pet_id_texto: str, ator_tipo: str, ator_id: str) -> list[dict]:
    """Histórico consolidado para o tutor vigente (ou clínica autorizada), com receitas e vacinas.

    Levanta SemAcesso se o Cadastro Animal negar, e client.CadastroAnimalIndisponivel se ele estiver fora.
    """
    pet_id = _pet_id(pet_id_texto)
    if pet_id is None or ator_tipo not in ("tutor", "clinica") or not ator_id:
        raise SemAcesso()
    try:
        await client.consultar_pet(pet_id, ator_id, ator_tipo)
    except (client.AcessoNegado, client.PetNaoEncontrado):
        raise SemAcesso()

    atendimentos = historico(s, pet_id)
    receitas = receituario.dos_atendimentos(s, [a.id for a in atendimentos])
    vacinacoes = vacinacao.dos_atendimentos(s, [a.id for a in atendimentos])
    nomes_clinicas, vets = {}, {}
    resultado = []
    for a in atendimentos:
        if a.clinica_id not in nomes_clinicas:
            c = clinicas.obter(s, a.clinica_id)
            nomes_clinicas[a.clinica_id] = c.nome_fantasia if c else "—"
        if a.veterinario_id not in vets:
            vets[a.veterinario_id] = veterinarios.obter(s, a.veterinario_id)
        vet = vets[a.veterinario_id]
        receita = receitas.get(a.id)
        resultado.append({
            "id": a.id, "data": a.data,
            "clinica_id": a.clinica_id, "clinica_nome": nomes_clinicas[a.clinica_id],
            "veterinario_nome": vet.nome if vet else "—", "veterinario_crmv": vet.crmv if vet else "—",
            "motivo": a.motivo, "anamnese": a.anamnese, "peso_kg": a.peso_kg, "temperatura_c": a.temperatura_c,
            "diagnostico": a.diagnostico, "conduta": a.conduta,
            "versao": a.versao, "atualizado_em": a.atualizado_em,
            "receita": None if receita is None else {
                "emitida_em": receita.emitida_em, "versao": receita.versao,
                "itens": receituario.itens_como_dicts(receita)},
            "vacinas": vacinacao.itens_como_dicts(vacinacoes.get(a.id)),
        })
    return resultado
