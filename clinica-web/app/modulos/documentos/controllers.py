"""Rotas do módulo documentos (ADR-006): envio e download pela clínica, e API de leitura para o Tutor Web.

A lista de documentos aparece na página do pet no prontuário. Os arquivos sempre passam pelo
backend, que confere o acesso ao pet no Cadastro Animal antes de entregá-los.
"""

from datetime import date
from urllib.parse import quote, urlencode
from uuid import UUID

from fastapi import APIRouter, Depends, Header, HTTPException, Request
from fastapi.responses import RedirectResponse, Response
from sqlalchemy.orm import Session

from app.core.db import sessao
from app.core.templates import templates
from app.integracoes.cadastro_animal import client
from app.integracoes.tutor_web import client as tutor_web
from app.modulos.cadastro import services as cadastro
from app.modulos.clinicas import services as clinicas
from app.modulos.documentos import services
from app.modulos.documentos.contratos import DocumentoResumo
from app.modulos.documentos.models import TIPOS

router = APIRouter(prefix="/documentos", tags=["documentos"])


def download(conteudo: bytes, content_type: str, nome: str) -> Response:
    """Sempre como anexo, com o tipo conferido no envio: o navegador não executa o arquivo na página."""
    ascii_ = nome.encode("ascii", "replace").decode().replace('"', "").replace("?", "_")
    return Response(conteudo, media_type=content_type, headers={
        "Content-Disposition": f"attachment; filename=\"{ascii_}\"; filename*=UTF-8''{quote(nome)}",
        "X-Content-Type-Options": "nosniff",
    })


def _prontuario(clinica_id, pet_id, ancora: str = "", **extra) -> RedirectResponse:
    """Volta ao prontuário do pet. Os IDs viram UUID antes de entrar na URL: nada do formulário
    chega cru ao redirect, e um ID inválido responde 404."""
    try:
        query = {"clinica_id": str(UUID(str(clinica_id))), "pet_id": str(UUID(str(pet_id))), **extra}
    except ValueError:
        raise HTTPException(404, "Pet ou clínica não encontrados.")
    return RedirectResponse("/prontuario?" + urlencode(query) + ancora, status_code=303)


def _voltar(clinica_id, pet_id) -> RedirectResponse:
    return _prontuario(clinica_id, pet_id)


def _tela(request: Request, s: Session, clinica_id: str, pet, form: dict, erros: dict, status_code=200):
    return templates.TemplateResponse(request, "documentos/novo.html", {
        "clinica_id": clinica_id, "clinica": clinicas.obter(s, clinica_id), "pet": pet,
        "tipos": TIPOS, "form": form, "erros": erros,
    }, status_code=status_code)


@router.get("/novo")
async def novo(request: Request, clinica_id: str, pet_id: str, s: Session = Depends(sessao)):
    acesso = await cadastro.consultar_pet(s, pet_id, clinica_id)
    if acesso.erro:
        return _voltar(clinica_id, pet_id)
    return _tela(request, s, clinica_id, acesso.pet, {"data": date.today().isoformat()}, {})


@router.post("/novo")
async def enviar(request: Request, s: Session = Depends(sessao)):
    form = await request.form()
    clinica_id, pet_id = form.get("clinica_id", ""), form.get("pet_id", "")
    arquivo = form.get("arquivo")
    nome, conteudo = None, None
    if arquivo is not None and hasattr(arquivo, "read"):
        nome = arquivo.filename
        conteudo = await arquivo.read(services.TAMANHO_MAXIMO + 1)   # um byte a mais denuncia o excesso
    campos = {k: v for k, v in form.items() if isinstance(v, str)}
    r = await services.enviar(s, clinica_id, pet_id, campos, nome, conteudo)
    if r.documento:
        return _prontuario(clinica_id, pet_id, "#documentos", documento=1)
    if r.erro:   # sem acesso ou Cadastro Animal fora: o prontuário mostra o motivo
        return _voltar(clinica_id, pet_id)
    acesso = await cadastro.consultar_pet(s, pet_id, clinica_id)
    return _tela(request, s, clinica_id, acesso.pet, campos, r.erros, status_code=422)


@router.get("/{documento_id}/arquivo")
async def arquivo(documento_id: str, clinica_id: str, s: Session = Depends(sessao)):
    achado = await services.arquivo_para_clinica(s, documento_id, clinica_id)
    if achado is None:
        raise HTTPException(404, "Documento não encontrado.")
    doc, conteudo = achado
    return download(conteudo, doc.content_type, doc.nome_arquivo)


@router.post("/{documento_id}/remover")
async def remover(documento_id: str, request: Request, s: Session = Depends(sessao)):
    clinica_id = (await request.form()).get("clinica_id", "")
    r = await services.remover(s, documento_id, clinica_id)
    if r.documento is None:
        raise HTTPException(404, "Documento não encontrado.")
    if r.erro:
        raise HTTPException(403, r.erro)
    return _prontuario(clinica_id, r.documento.pet_id, "#documentos")


@router.get("/tutor/{pet_id}/{documento_id}")
async def arquivo_do_tutor(pet_id: UUID, documento_id: UUID, clinica_id: str):
    """Documento compartilhado pelo tutor: vem do Tutor Web, que confere o acesso desta clínica."""
    try:
        achado = await tutor_web.baixar_documento(pet_id, documento_id, clinica_id)
    except tutor_web.TutorWebIndisponivel:
        raise HTTPException(503, "O MyPetVet Tutor está indisponível no momento. Tente novamente em instantes.")
    if achado is None:
        raise HTTPException(404, "Documento não encontrado ou não compartilhado.")
    content_type, nome, conteudo = achado
    return download(conteudo, content_type, nome)


# ---------- API (Tutor Web) ----------

api = APIRouter(prefix="/api/pets", tags=["documentos-api"])


@api.get("/{pet_id}/documentos", response_model=list[DocumentoResumo])
async def api_listar(pet_id: str, s: Session = Depends(sessao),
                     x_ator_tipo: str = Header(""), x_ator_id: str = Header("")):
    """Documentos enviados pelas clínicas. 404 para pet inexistente ou sem acesso (não revela o pet)."""
    try:
        return await services.do_pet_para_ator(s, pet_id, x_ator_tipo, x_ator_id)
    except services.SemAcesso:
        raise HTTPException(404, "Pet não encontrado.")
    except client.CadastroAnimalIndisponivel:
        raise HTTPException(503, "Cadastro Animal indisponível.")


@api.get("/{pet_id}/documentos/{documento_id}/arquivo")
async def api_arquivo(pet_id: str, documento_id: str, s: Session = Depends(sessao),
                      x_ator_tipo: str = Header(""), x_ator_id: str = Header("")):
    try:
        doc, conteudo = await services.arquivo_para_ator(s, pet_id, documento_id, x_ator_tipo, x_ator_id)
    except services.SemAcesso:
        raise HTTPException(404, "Documento não encontrado.")
    except client.CadastroAnimalIndisponivel:
        raise HTTPException(503, "Cadastro Animal indisponível.")
    return download(conteudo, doc.content_type, doc.nome_arquivo)
