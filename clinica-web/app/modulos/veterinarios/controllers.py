"""Rotas do módulo veterinarios: a clínica cadastra e desativa os seus veterinários."""

from fastapi import APIRouter, Depends, HTTPException, Request
from fastapi.responses import RedirectResponse
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.modulos.clinicas import services as clinicas
from app.modulos.veterinarios import services
from app.modulos.veterinarios.models import SITUACOES

router = APIRouter(prefix="/veterinarios", tags=["veterinarios"])


def _tela(request: Request, s: Session, clinica_id: str, status_code: int = 200, **extra):
    ativas = clinicas.listar(s, situacao="ativa")
    clinica_id = clinica_id or (str(ativas[0].id) if ativas else "")
    return templates.TemplateResponse(request, "veterinarios/lista.html", {
        "form": {}, "erros": {}, **extra,
        "clinicas": ativas,
        "clinica_id": clinica_id,
        "veterinarios": services.listar(s, clinica_id),
        "ufs": sorted(clinicas.UFS),
    }, status_code=status_code)


@router.get("")
def lista(request: Request, clinica_id: str = "", criado: str = "", s: Session = Depends(sessao)):
    return _tela(request, s, clinica_id, criado=criado)


@router.post("")
async def criar(request: Request, s: Session = Depends(sessao)):
    form = dict(await request.form())
    clinica_id = form.get("clinica_id", "")
    try:
        services.criar(s, clinica_id, form)
    except services.DadosInvalidos as e:
        return _tela(request, s, clinica_id, form=form, erros=e.erros, status_code=422)
    return RedirectResponse(f"/veterinarios?clinica_id={clinica_id}&criado=1", status_code=303)


@router.post("/{veterinario_id}/situacao")
async def situacao(veterinario_id: str, request: Request, s: Session = Depends(sessao)):
    nova = (await request.form()).get("situacao", "")
    vet = services.alterar_situacao(s, veterinario_id, nova) if nova in SITUACOES else None
    if vet is None:
        raise HTTPException(404)
    return RedirectResponse(f"/veterinarios?clinica_id={vet.clinica_id}", status_code=303)
