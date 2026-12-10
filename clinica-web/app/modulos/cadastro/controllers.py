"""Rotas do módulo cadastro (o "C" do MVC). Recebem, chamam o service e escolhem a view."""

from fastapi import APIRouter, Request

from app.core.config import CLINICAS_DEMO
from app.core.templates import templates
from app.modulos.cadastro import services

router = APIRouter(prefix="/pets", tags=["cadastro"])


@router.get("/consulta")
async def consulta(request: Request, pet_id: str = "", clinica_id: str = CLINICAS_DEMO[0].id):
    resultado = await services.consultar_pet(pet_id, clinica_id) if pet_id else None
    return templates.TemplateResponse(request, "cadastro/consulta.html", {
        "clinicas": CLINICAS_DEMO,
        "clinica_id": clinica_id,
        "pet_id": pet_id,
        "resultado": resultado,
    })
