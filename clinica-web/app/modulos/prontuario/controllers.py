"""Rotas do módulo prontuario: telas do veterinário e API de leitura para o Tutor Web (ADR-004 e ADR-005)."""

from datetime import date

from fastapi import APIRouter, Depends, Header, HTTPException, Request
from fastapi.responses import RedirectResponse
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.integracoes.cadastro_animal import client
from app.integracoes.tutor_web import client as tutor_web
from app.modulos.cadastro import services as cadastro
from app.modulos.clinicas import services as clinicas
from app.modulos.documentos import services as documentos
from app.modulos.documentos.models import TIPOS as TIPOS_DOCUMENTO
from app.modulos.prontuario import services
from app.modulos.prontuario.contratos import AtendimentoHistorico
from app.modulos.receituario import services as receituario
from app.modulos.vacinacao import services as vacinacao
from app.modulos.veterinarios import services as veterinarios

router = APIRouter(prefix="/prontuario", tags=["prontuario"])


def _nome_clinica(s: Session, clinica_id) -> str:
    c = clinicas.obter(s, clinica_id)
    return c.nome_fantasia if c else "—"


def _clinicas(s: Session, clinica_id: str):
    ativas = cadastro.clinicas_para_agir(s)
    return ativas, clinica_id or (str(ativas[0].id) if ativas else "")


@router.get("")
async def pet(request: Request, clinica_id: str = "", pet_id: str = "", documento: str = "",
              s: Session = Depends(sessao)):
    """Histórico consolidado do pet, visto pela clínica autorizada."""
    ativas, clinica_id = _clinicas(s, clinica_id)
    contexto = {"clinicas": ativas, "clinica_id": clinica_id, "pet_id": pet_id}
    if pet_id:
        acesso = await services.pet_para_atender(s, clinica_id, pet_id)
        contexto["erro"] = acesso.erro
        contexto["sem_acesso"] = acesso.sem_acesso   # ADR-007: oferece "Pedir acesso ao tutor"
        if acesso.pet:
            atendimentos = services.historico(s, acesso.pet.id)
            contexto.update(
                pet=acesso.pet,
                atendimentos=atendimentos,
                receitas=receituario.dos_atendimentos(s, [a.id for a in atendimentos]),
                vacinacoes=vacinacao.dos_atendimentos(s, [a.id for a in atendimentos]),
                nomes_clinicas={a.clinica_id: _nome_clinica(s, a.clinica_id) for a in atendimentos},
                vets={a.veterinario_id: veterinarios.obter(s, a.veterinario_id) for a in atendimentos},
            )
            # Registros feitos pelo tutor no Tutor Web (ADR-005): só leitura. Se o Tutor estiver fora, só um aviso.
            try:
                contexto["registros_tutor"] = await tutor_web.registros_saude(acesso.pet.id, clinica_id)
            except tutor_web.TutorWebIndisponivel:
                contexto["aviso_tutor"] = "Os registros feitos pelo tutor estão indisponíveis no momento."
            # Exames e documentos (ADR-006): os das clínicas e os que o tutor compartilhou.
            docs = documentos.do_pet(s, acesso.pet.id)
            contexto.update(documentos=docs, documento_salvo=documento, tipos_documento=TIPOS_DOCUMENTO,
                            nomes_clinicas_docs={d.clinica_id: _nome_clinica(s, d.clinica_id) for d in docs})
            try:
                contexto["documentos_tutor"] = await tutor_web.documentos_compartilhados(acesso.pet.id, clinica_id)
            except tutor_web.TutorWebIndisponivel:
                contexto["aviso_documentos_tutor"] = "Os documentos compartilhados pelo tutor estão indisponíveis no momento."
    return templates.TemplateResponse(request, "prontuario/pet.html", contexto)


# ---------- novo atendimento ----------

def _tela_form(request, s, clinica_id, pet, form, erros, linhas, vacinas, status_code=200, **extra):
    return templates.TemplateResponse(request, "prontuario/form.html", {
        "clinica_id": clinica_id,
        "clinica": clinicas.obter(s, clinica_id),
        "pet": pet,
        "veterinarios": veterinarios.listar(s, clinica_id, situacao="ativo"),
        "opcoes_receita": receituario.opcoes(s),
        "opcoes_vacinas": vacinacao.opcoes(s),
        "form": form, "erros": erros, "linhas": linhas, "vacinas": vacinas, **extra,
    }, status_code=status_code)


@router.get("/novo")
async def novo(request: Request, clinica_id: str, pet_id: str, s: Session = Depends(sessao)):
    acesso = await services.pet_para_atender(s, clinica_id, pet_id)
    if acesso.erro:
        return RedirectResponse(f"/prontuario?clinica_id={clinica_id}&pet_id={pet_id}", status_code=303)
    return _tela_form(request, s, clinica_id, acesso.pet, {"data": date.today().isoformat()}, {},
                      receituario.linhas_do_formulario([]), vacinacao.linhas_do_formulario([]))


@router.post("/novo")
async def registrar(request: Request, s: Session = Depends(sessao)):
    form = dict(await request.form())
    clinica_id, pet_id = form.get("clinica_id", ""), form.get("pet_id", "")
    r = await services.registrar(s, clinica_id, pet_id, form)
    if r.atendimento:
        return RedirectResponse(f"/prontuario/atendimentos/{r.atendimento.id}?clinica_id={clinica_id}&salvo=1",
                                status_code=303)
    if r.erro:   # sem acesso ou Cadastro Animal fora: volta para o prontuário, que mostra o motivo
        return RedirectResponse(f"/prontuario?clinica_id={clinica_id}&pet_id={pet_id}", status_code=303)
    acesso = await services.pet_para_atender(s, clinica_id, pet_id)
    return _tela_form(request, s, clinica_id, acesso.pet, form, r.erros,
                      _linhas_do_post(form, "itens", receituario.CAMPOS_FORM),
                      _linhas_do_post(form, "vacinas", vacinacao.CAMPOS_FORM), status_code=422)


def _linhas_do_post(form: dict, prefixo: str, campos: tuple[str, ...]) -> list[dict]:
    """Reapresenta as linhas (receita ou vacinas) como foram enviadas, inclusive as com erro."""
    indices = sorted({int(k.split("-")[1]) for k in form if k.startswith(f"{prefixo}-") and k.split("-")[1].isdigit()})
    return [{c: form.get(f"{prefixo}-{i}-{c}") for c in campos} for i in indices]


# ---------- detalhe e edição ----------

async def _carregar(s: Session, atendimento_id: str, clinica_id: str):
    at = services.obter(s, atendimento_id)
    if at is None:
        raise HTTPException(404, "Atendimento não encontrado.")
    acesso = await services.pet_para_atender(s, clinica_id, str(at.pet_id))
    return at, acesso


@router.get("/atendimentos/{atendimento_id}")
async def detalhe(request: Request, atendimento_id: str, clinica_id: str = "", salvo: str = "",
                  s: Session = Depends(sessao)):
    ativas, clinica_id = _clinicas(s, clinica_id)
    at, acesso = await _carregar(s, atendimento_id, clinica_id)
    if acesso.erro:
        return RedirectResponse(f"/prontuario?clinica_id={clinica_id}&pet_id={at.pet_id}", status_code=303)
    receita = receituario.do_atendimento(s, at.id)
    vacinas = vacinacao.do_atendimento(s, at.id)
    return templates.TemplateResponse(request, "prontuario/atendimento.html", {
        "clinicas": ativas, "clinica_id": clinica_id, "salvo": salvo,
        "at": at, "pet": acesso.pet,
        "clinica_autora": clinicas.obter(s, at.clinica_id),
        "vet": veterinarios.obter(s, at.veterinario_id),
        "pode_editar": str(at.clinica_id) == clinica_id,
        "versoes": services.linha_do_tempo(s, at),
        "receita": receita,
        "itens": receituario.itens_como_dicts(receita),
        "versoes_receita": [
            {"versao": v.versao, "itens": v.itens, "em": v.substituida_em, "por": veterinarios.obter(s, v.substituida_por)}
            for v in (receituario.versoes(s, receita.id) if receita else [])
        ],
        "vacinas": vacinacao.itens_como_dicts(vacinas),
        "versoes_vacinas": [
            {"versao": v.versao, "vacinas": v.vacinas, "em": v.substituida_em, "por": veterinarios.obter(s, v.substituida_por)}
            for v in (vacinacao.versoes(s, vacinas.id) if vacinas else [])
        ],
    })


def _tela_edicao(request, s, at, pet, clinica_id, form, erros, linhas, vacinas, status_code=200, erro=None):
    """O formulário de edição leva as versões vistas (atendimento, receita e vacinas) para detectar edição simultânea."""
    return _tela_form(request, s, clinica_id, pet, form, erros, linhas, vacinas, status_code=status_code,
                      at=at, erro=erro)


@router.get("/atendimentos/{atendimento_id}/editar")
async def editar(request: Request, atendimento_id: str, clinica_id: str, s: Session = Depends(sessao)):
    at, acesso = await _carregar(s, atendimento_id, clinica_id)
    if acesso.erro or str(at.clinica_id) != clinica_id:
        return RedirectResponse(f"/prontuario/atendimentos/{at.id}?clinica_id={clinica_id}", status_code=303)
    receita = receituario.do_atendimento(s, at.id)
    vacinas = vacinacao.do_atendimento(s, at.id)
    form = {c: ("" if getattr(at, c) is None else str(getattr(at, c))) for c in services.CAMPOS}
    form["versao"] = str(at.versao)
    form["receita_versao"] = str(receita.versao if receita else 0)
    form["vacinacao_versao"] = str(vacinas.versao if vacinas else 0)
    return _tela_edicao(request, s, at, acesso.pet, clinica_id, form, {},
                        receituario.linhas_do_formulario(receituario.itens_como_dicts(receita)),
                        vacinacao.linhas_do_formulario(vacinacao.itens_como_dicts(vacinas)))


@router.post("/atendimentos/{atendimento_id}/editar")
async def salvar_edicao(request: Request, atendimento_id: str, s: Session = Depends(sessao)):
    form = dict(await request.form())
    clinica_id = form.get("clinica_id", "")
    r = await services.editar(s, atendimento_id, clinica_id, form)
    if r.nao_encontrado:
        raise HTTPException(404, "Atendimento não encontrado.")
    if not r.erros and not r.erro:
        return RedirectResponse(f"/prontuario/atendimentos/{atendimento_id}?clinica_id={clinica_id}&salvo=1",
                                status_code=303)
    acesso = await services.pet_para_atender(s, clinica_id, str(r.atendimento.pet_id))
    return _tela_edicao(request, s, r.atendimento, acesso.pet, clinica_id, form, r.erros,
                        _linhas_do_post(form, "itens", receituario.CAMPOS_FORM),
                        _linhas_do_post(form, "vacinas", vacinacao.CAMPOS_FORM),
                        status_code=422 if r.erros else 409, erro=r.erro)


# ---------- API (Tutor Web) ----------

api = APIRouter(prefix="/api/pets", tags=["prontuario-api"])


@api.get("/{pet_id}/historico", response_model=list[AtendimentoHistorico])
async def api_historico(pet_id: str, s: Session = Depends(sessao),
                        x_ator_tipo: str = Header(""), x_ator_id: str = Header("")):
    """Histórico clínico consolidado do pet, com receitas e vacinas aplicadas.

    O tutor envia a identidade de teste (X-Ator-Tipo: tutor, X-Ator-Id: id do tutor). A Clínica Web
    pergunta ao Cadastro Animal se ele é o tutor vigente. 404 tanto para pet inexistente quanto
    para sem acesso, para não revelar a existência do pet.
    """
    try:
        return await services.historico_para_ator(s, pet_id, x_ator_tipo, x_ator_id)
    except services.SemAcesso:
        raise HTTPException(404, "Pet não encontrado.")
    except client.CadastroAnimalIndisponivel:
        raise HTTPException(503, "Cadastro Animal indisponível.")
