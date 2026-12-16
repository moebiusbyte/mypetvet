"""Rotas do módulo acesso (ADR-007): a clínica pede acesso ao tutor e acompanha os pedidos."""

from urllib.parse import urlencode
from uuid import UUID

from fastapi import APIRouter, Depends, Request
from fastapi.responses import RedirectResponse
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.modulos.acesso import services
from app.modulos.cadastro import services as cadastro

router = APIRouter(prefix="/acesso", tags=["acesso"])

MENSAGENS = {
    "criado": "Pedido enviado. O tutor vê o pedido no MyPetVet Tutor e pode aprovar ou recusar.",
    "existente": "Já havia um pedido desta clínica aguardando o tutor para este pet.",
    "ja-tem-acesso": "Esta clínica já tem acesso a este pet.",
    "cancelado": "Pedido cancelado.",
}


def _lista(clinica_id, **extra) -> RedirectResponse:
    """Volta para a lista de pedidos. Só valores conhecidos entram na URL."""
    try:
        query = {"clinica_id": str(UUID(str(clinica_id)))}
    except ValueError:
        query = {}
    query.update({k: v for k, v in extra.items() if k == "msg" and v in MENSAGENS})
    return RedirectResponse("/acesso/pedidos?" + urlencode(query), status_code=303)


@router.get("/pedidos")
async def pedidos(request: Request, clinica_id: str = "", msg: str = "", erro: str = "",
                  s: Session = Depends(sessao)):
    ativas = cadastro.clinicas_para_agir(s)
    clinica_id = clinica_id or (str(ativas[0].id) if ativas else "")
    lista = await services.da_clinica(s, clinica_id) if clinica_id else services.ListaPedidos()
    return templates.TemplateResponse(request, "acesso/pedidos.html", {
        "clinicas": ativas, "clinica_id": clinica_id, "lista": lista,
        "mensagem": MENSAGENS.get(msg), "erro": erro,
    })


@router.post("/pedidos")
async def pedir(request: Request, s: Session = Depends(sessao)):
    form = await request.form()
    clinica_id = str(form.get("clinica_id", ""))
    r = await services.pedir(s, clinica_id, str(form.get("pet_id", "")))
    if r.erro:
        # Sem redirect: a mensagem vem do Cadastro Animal e não deve ir para a URL.
        ativas = cadastro.clinicas_para_agir(s)
        lista = await services.da_clinica(s, clinica_id)
        return templates.TemplateResponse(request, "acesso/pedidos.html", {
            "clinicas": ativas, "clinica_id": clinica_id, "lista": lista, "mensagem": None, "erro": r.erro,
        }, status_code=422)
    return _lista(clinica_id, msg=r.situacao)


@router.post("/pedidos/{pet_id}/{pedido_id}/cancelar")
async def cancelar(pet_id: str, pedido_id: str, request: Request, s: Session = Depends(sessao)):
    clinica_id = str((await request.form()).get("clinica_id", ""))
    erro = await services.cancelar(s, clinica_id, pet_id, pedido_id)
    if erro:
        ativas = cadastro.clinicas_para_agir(s)
        lista = await services.da_clinica(s, clinica_id)
        return templates.TemplateResponse(request, "acesso/pedidos.html", {
            "clinicas": ativas, "clinica_id": clinica_id, "lista": lista, "mensagem": None, "erro": erro,
        }, status_code=409)
    return _lista(clinica_id, msg="cancelado")
