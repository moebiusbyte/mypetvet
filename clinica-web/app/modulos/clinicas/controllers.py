"""Rotas do módulo clinicas: telas do administrador e API de leitura para os outros sistemas."""

from fastapi import APIRouter, Depends, HTTPException, Request
from fastapi.responses import RedirectResponse
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.modulos.clinicas import services
from app.modulos.clinicas.contratos import ClinicaResumo
from app.modulos.clinicas.models import SITUACOES

# ---------- telas (administrador da clínica) ----------
# Sem autenticação nesta etapa: qualquer pessoa com acesso à Clínica Web cadastra.

router = APIRouter(prefix="/clinicas", tags=["clinicas"])


@router.get("")
def lista(request: Request, criada: str | None = None, s: Session = Depends(sessao)):
    return templates.TemplateResponse(request, "clinicas/lista.html", {
        "clinicas": services.listar(s),
        "criada": criada,
    })


@router.get("/nova")
def nova(request: Request):
    return templates.TemplateResponse(request, "clinicas/nova.html", {"form": {}, "erros": {}, "ufs": sorted(services.UFS)})


@router.post("/nova")
async def criar(request: Request, s: Session = Depends(sessao)):
    form = dict(await request.form())
    try:
        clinica = services.criar(s, form)
    except services.DadosInvalidos as e:
        return templates.TemplateResponse(request, "clinicas/nova.html",
                                          {"form": form, "erros": e.erros, "ufs": sorted(services.UFS)},
                                          status_code=422)
    return RedirectResponse(f"/clinicas?criada={clinica.id}", status_code=303)


@router.post("/{clinica_id}/situacao")
async def situacao(clinica_id: str, request: Request, s: Session = Depends(sessao)):
    nova_situacao = (await request.form()).get("situacao", "")
    if nova_situacao not in SITUACOES or services.alterar_situacao(s, clinica_id, nova_situacao) is None:
        raise HTTPException(404)
    return RedirectResponse("/clinicas", status_code=303)


# ---------- API (Tutor Web e Cadastro Animal) ----------

api = APIRouter(prefix="/api/clinicas", tags=["clinicas-api"])


@api.get("", response_model=list[ClinicaResumo])
def api_listar(situacao: str | None = None, s: Session = Depends(sessao)):
    """Lista clínicas. O Tutor usa ?situacao=ativa para montar o combo."""
    return services.listar(s, situacao)


@api.get("/{clinica_id}", response_model=ClinicaResumo)
def api_obter(clinica_id: str, s: Session = Depends(sessao)):
    """Usado pelo Cadastro Animal para validar uma clínica antes de registrar uma autorização."""
    clinica = services.obter(s, clinica_id)
    if clinica is None:
        raise HTTPException(404, "Clínica não encontrada.")
    return clinica
