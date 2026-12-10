"""Rotas do módulo cadastro (o "C" do MVC). Recebem, chamam o service e escolhem a view."""

from fastapi import APIRouter, Depends, Request
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.modulos.cadastro import services

router = APIRouter(prefix="/pets", tags=["cadastro"])


@router.get("/consulta")
async def consulta(request: Request, pet_id: str = "", clinica_id: str = "", s: Session = Depends(sessao)):
    clinicas = services.clinicas_para_agir(s)
    if not clinica_id and clinicas:
        clinica_id = str(clinicas[0].id)
    resultado = await services.consultar_pet(s, pet_id, clinica_id) if pet_id else None
    return templates.TemplateResponse(request, "cadastro/consulta.html", {
        "clinicas": clinicas,
        "clinica_id": clinica_id,
        "pet_id": pet_id,
        "resultado": resultado,
    })
