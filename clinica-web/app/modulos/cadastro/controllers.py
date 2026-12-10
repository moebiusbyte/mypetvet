"""Rotas do módulo cadastro (o "C" do MVC). Recebem, chamam o service e escolhem a view."""

from fastapi import APIRouter, Depends, Request
from fastapi.responses import RedirectResponse
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.modulos.cadastro import services

router = APIRouter(prefix="/pets", tags=["cadastro"])


def _clinica_padrao(clinicas, clinica_id: str) -> str:
    return clinica_id or (str(clinicas[0].id) if clinicas else "")


@router.get("/consulta")
async def consulta(request: Request, pet_id: str = "", clinica_id: str = "", novo: str = "",
                   s: Session = Depends(sessao)):
    clinicas = services.clinicas_para_agir(s)
    clinica_id = _clinica_padrao(clinicas, clinica_id)
    resultado = await services.consultar_pet(s, pet_id, clinica_id) if pet_id else None
    return templates.TemplateResponse(request, "cadastro/consulta.html", {
        "clinicas": clinicas,
        "clinica_id": clinica_id,
        "pet_id": pet_id,
        "resultado": resultado,
        "novo": novo,
    })


# ---------- cadastro pela clínica (ADR-003) ----------

def _tela_novo(request: Request, s: Session, clinica_id: str, etapa: str, status_code: int = 200, **extra):
    clinicas = services.clinicas_para_agir(s)
    contexto = {"form": {}, "erros": {}, **extra}
    return templates.TemplateResponse(request, "cadastro/novo.html", {
        **contexto,
        "clinicas": clinicas,
        "clinica_id": _clinica_padrao(clinicas, clinica_id),
        "etapa": etapa,                       # "microchip" ou "dados"
    }, status_code=status_code)


@router.get("/novo")
def novo(request: Request, clinica_id: str = "", s: Session = Depends(sessao)):
    """Passo 1: informar o microchip (ou seguir sem)."""
    return _tela_novo(request, s, clinica_id, "microchip")


@router.post("/novo/microchip")
async def verificar_microchip(request: Request, s: Session = Depends(sessao)):
    form = dict(await request.form())
    clinica_id = form.get("clinica_id", "")
    r = await services.verificar_microchip(s, clinica_id, form.get("microchip", ""))
    if r.erro or r.pet_existente:
        return _tela_novo(request, s, clinica_id, "microchip", form=form, erro=r.erro, pet_existente=r.pet_existente)
    # Microchip livre (ou sem microchip): passo 2 com o microchip já preenchido.
    return _tela_novo(request, s, clinica_id, "dados",
                      form={"microchip": services.limpar_microchip(form.get("microchip"))})


@router.post("/novo")
async def cadastrar(request: Request, s: Session = Depends(sessao)):
    """Passo 2: tutor (CPF) e dados do pet."""
    form = dict(await request.form())
    clinica_id = form.get("clinica_id", "")
    r = await services.cadastrar_pet(s, clinica_id, form)
    if r.pet is None:
        return _tela_novo(request, s, clinica_id, "dados", form=form, erros=r.erros, erro=r.erro, status_code=422)
    novo = "tutor-novo" if r.tutor_criado else "tutor-existente"
    return RedirectResponse(f"/pets/consulta?clinica_id={clinica_id}&pet_id={r.pet.id}&novo={novo}", status_code=303)
