"""Regras do módulo documentos (ADR-006).

- A clínica só envia documento de pet ao qual tem acesso no Cadastro Animal.
- O tutor vigente e as clínicas autorizadas veem os documentos de todas as clínicas,
  como no histórico clínico (ADR-004).
- Só a clínica autora remove o seu documento; ele fica guardado como removido.
- Arquivo: PDF, JPEG ou PNG, até 10 MB, com o tipo conferido pelo conteúdo.
"""

import uuid
from dataclasses import dataclass, field
from datetime import date, datetime, timezone
from pathlib import PurePath

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.integracoes.cadastro_animal import client
from app.modulos.cadastro import services as cadastro
from app.modulos.clinicas import services as clinicas
from app.modulos.documentos.models import TIPOS, Documento, DocumentoArquivo

TAMANHO_MAXIMO = 10 * 1024 * 1024   # 10 MB

# Assinatura dos primeiros bytes de cada formato aceito.
_ASSINATURAS = {
    b"%PDF-": "application/pdf",
    b"\xff\xd8\xff": "image/jpeg",
    b"\x89PNG\r\n\x1a\n": "image/png",
}


class SemAcesso(Exception):
    """O ator não pode ver os documentos deste pet (ou o documento não existe)."""


@dataclass
class Resultado:
    documento: Documento | None = None
    erros: dict[str, str] = field(default_factory=dict)
    erro: str | None = None


def tipo_do_conteudo(conteudo: bytes) -> str | None:
    """Content-Type pelo conteúdo do arquivo; None se não for PDF, JPEG ou PNG."""
    return next((ct for assinatura, ct in _ASSINATURAS.items() if conteudo.startswith(assinatura)), None)


def _nome_arquivo(nome: str | None) -> str:
    """Só o nome, sem pastas, com até 200 caracteres."""
    nome = PurePath((nome or "").replace("\\", "/")).name.strip()
    return (nome or "arquivo")[-200:]


def _uuid(texto) -> uuid.UUID | None:
    try:
        return uuid.UUID(str(texto).strip())
    except ValueError:
        return None


def validar(form: dict, nome_arquivo: str | None, conteudo: bytes | None) -> tuple[dict, dict[str, str]]:
    d = {"tipo": (form.get("tipo") or "").strip(), "descricao": (form.get("descricao") or "").strip()}
    erros = {}
    if d["tipo"] not in TIPOS:
        erros["tipo"] = "Escolha o tipo do documento."
    try:
        d["data"] = date.fromisoformat(form.get("data") or "")
        if d["data"] > date.today():
            erros["data"] = "Data no futuro."
    except ValueError:
        erros["data"] = "Informe a data do documento."
    if not d["descricao"]:
        erros["descricao"] = "Descreva o documento (ex.: hemograma completo)."
    elif len(d["descricao"]) > 300:
        erros["descricao"] = "Descrição com até 300 caracteres."
    if not conteudo:
        erros["arquivo"] = "Escolha o arquivo."
    elif len(conteudo) > TAMANHO_MAXIMO:
        erros["arquivo"] = "Arquivo com até 10 MB."
    else:
        d["content_type"] = tipo_do_conteudo(conteudo)
        if d["content_type"] is None:
            erros["arquivo"] = "Envie um PDF, JPEG ou PNG."
    d["nome_arquivo"] = _nome_arquivo(nome_arquivo)
    return d, erros


# ---------- clínica (telas) ----------

async def enviar(s: Session, clinica_id: str, pet_id: str, form: dict,
                 nome_arquivo: str | None, conteudo: bytes | None) -> Resultado:
    acesso = await cadastro.consultar_pet(s, pet_id, clinica_id)
    if acesso.erro:
        return Resultado(erro=acesso.erro)
    dados, erros = validar(form, nome_arquivo, conteudo)
    if erros:
        return Resultado(erros=erros)
    doc = Documento(id=uuid.uuid4(), pet_id=acesso.pet.id, clinica_id=uuid.UUID(clinica_id),
                    tamanho=len(conteudo), **dados)
    s.add(doc)
    s.flush()
    s.add(DocumentoArquivo(documento_id=doc.id, conteudo=conteudo))
    s.commit()                     # documento e arquivo juntos
    return Resultado(documento=doc)


def do_pet(s: Session, pet_id: uuid.UUID) -> list[Documento]:
    """Documentos de todas as clínicas para o pet, do mais recente para o mais antigo. Sem o arquivo."""
    return list(s.scalars(select(Documento)
                          .where(Documento.pet_id == pet_id, Documento.removido_em.is_(None))
                          .order_by(Documento.data.desc(), Documento.criado_em.desc())))


def obter(s: Session, documento_id) -> Documento | None:
    did = _uuid(documento_id)
    doc = s.get(Documento, did) if did else None
    return doc if doc is not None and doc.removido_em is None else None


async def remover(s: Session, documento_id: str, clinica_id: str) -> Resultado:
    doc = obter(s, documento_id)
    if doc is None:
        return Resultado(erro="Documento não encontrado.")
    if str(doc.clinica_id) != clinica_id:
        return Resultado(documento=doc, erro="Só a clínica que enviou o documento pode removê-lo.")
    acesso = await cadastro.consultar_pet(s, str(doc.pet_id), clinica_id)
    if acesso.erro:
        return Resultado(documento=doc, erro=acesso.erro)
    doc.removido_em = datetime.now(timezone.utc)
    s.commit()
    return Resultado(documento=doc)


def conteudo(s: Session, doc: Documento) -> bytes:
    return s.get(DocumentoArquivo, doc.id).conteudo


async def arquivo_para_clinica(s: Session, documento_id: str, clinica_id: str) -> tuple[Documento, bytes] | None:
    """Download pela tela da clínica: confere o acesso ao pet antes de entregar o arquivo."""
    doc = obter(s, documento_id)
    if doc is None:
        return None
    acesso = await cadastro.consultar_pet(s, str(doc.pet_id), clinica_id)
    if acesso.erro:
        return None
    return doc, conteudo(s, doc)


# ---------- leitura pela API (Tutor Web) ----------

async def _conferir_ator(pet_id: uuid.UUID | None, ator_tipo: str, ator_id: str) -> None:
    """Levanta SemAcesso se o Cadastro Animal negar; client.CadastroAnimalIndisponivel se estiver fora."""
    if pet_id is None or ator_tipo not in ("tutor", "clinica") or not ator_id:
        raise SemAcesso()
    try:
        await client.consultar_pet(pet_id, ator_id, ator_tipo)
    except (client.AcessoNegado, client.PetNaoEncontrado):
        raise SemAcesso()


async def do_pet_para_ator(s: Session, pet_id_texto: str, ator_tipo: str, ator_id: str) -> list[dict]:
    pet_id = _uuid(pet_id_texto)
    await _conferir_ator(pet_id, ator_tipo, ator_id)
    nomes = {}
    resultado = []
    for d in do_pet(s, pet_id):
        if d.clinica_id not in nomes:
            c = clinicas.obter(s, d.clinica_id)
            nomes[d.clinica_id] = c.nome_fantasia if c else "—"
        resultado.append({
            "id": d.id, "clinica_id": d.clinica_id, "clinica_nome": nomes[d.clinica_id],
            "tipo": d.tipo, "data": d.data, "descricao": d.descricao,
            "nome_arquivo": d.nome_arquivo, "content_type": d.content_type, "tamanho": d.tamanho,
            "criado_em": d.criado_em,
        })
    return resultado


async def arquivo_para_ator(s: Session, pet_id_texto: str, documento_id: str,
                            ator_tipo: str, ator_id: str) -> tuple[Documento, bytes]:
    pet_id = _uuid(pet_id_texto)
    await _conferir_ator(pet_id, ator_tipo, ator_id)
    doc = obter(s, documento_id)
    if doc is None or doc.pet_id != pet_id:
        raise SemAcesso()
    return doc, conteudo(s, doc)
