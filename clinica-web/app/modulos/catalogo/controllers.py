"""Rotas do módulo catalogo: tela de manutenção e API de leitura para o Tutor Web."""

from fastapi import APIRouter, Depends, HTTPException, Request
from fastapi.responses import RedirectResponse
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.modulos.catalogo import services
from app.modulos.catalogo.contratos import ItemCatalogoResumo
from app.modulos.catalogo.models import SITUACOES, TIPOS

# ---------- tela (administradores das clínicas) ----------
# Sem autenticação nesta etapa, como o cadastro de clínicas.

router = APIRouter(prefix="/catalogo", tags=["catalogo"])


def _tela(request: Request, s: Session, status_code: int = 200, **extra):
    return templates.TemplateResponse(request, "catalogo/lista.html", {
        "form": {}, "erros": {}, **extra,
        "tipos": TIPOS,
        "itens": services.listar(s),
    }, status_code=status_code)


@router.get("")
def lista(request: Request, criado: str = "", s: Session = Depends(sessao)):
    return _tela(request, s, criado=criado)


@router.post("")
async def criar(request: Request, s: Session = Depends(sessao)):
    form = dict(await request.form())
    try:
        services.criar(s, form)
    except services.DadosInvalidos as e:
        return _tela(request, s, form=form, erros=e.erros, status_code=422)
    return RedirectResponse("/catalogo?criado=1", status_code=303)


@router.post("/{item_id}/situacao")
async def situacao(item_id: str, request: Request, s: Session = Depends(sessao)):
    nova = (await request.form()).get("situacao", "")
    if nova not in SITUACOES or services.alterar_situacao(s, item_id, nova) is None:
        raise HTTPException(404)
    return RedirectResponse("/catalogo", status_code=303)


# ---------- API (Tutor Web) ----------

api = APIRouter(prefix="/api/catalogo", tags=["catalogo-api"])


@api.get("", response_model=list[ItemCatalogoResumo])
def api_listar(tipo: str | None = None, situacao: str | None = None, s: Session = Depends(sessao)):
    """O Tutor usa ?tipo=vacina&situacao=ativo para montar o combo."""
    return services.listar(s, tipos=[tipo] if tipo else None, situacao=situacao)


@api.get("/{item_id}", response_model=ItemCatalogoResumo)
def api_obter(item_id: str, s: Session = Depends(sessao)):
    """O Tutor confere o item (existe, ativo, tipo certo) antes de gravar um registro."""
    item = services.obter(s, item_id)
    if item is None:
        raise HTTPException(404, "Item não encontrado.")
    return item
