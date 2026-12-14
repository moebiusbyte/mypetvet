"""Cliente HTTP do Tutor Web: registros de saúde feitos pelo tutor (ADR-005).

Compartilhamento nos dois sentidos: a clínica autorizada vê, só para leitura, as vacinas,
vermífugos e medicamentos que o tutor registrou. O Tutor confere o acesso no Cadastro Animal.
"""

from email.message import Message
from uuid import UUID

import httpx

from app.core.config import TUTOR_WEB_URL

TIMEOUT = httpx.Timeout(5.0)
TIPOS = {"vacina": "Vacina", "vermifugo": "Vermífugo", "medicamento": "Medicamento"}


class TutorWebIndisponivel(Exception):
    pass


async def registros_saude(pet_id: UUID, clinica_id: str) -> list[dict]:
    """Registros do tutor para este pet. Lista vazia se a clínica não tiver acesso (404)."""
    try:
        async with httpx.AsyncClient(base_url=TUTOR_WEB_URL, timeout=TIMEOUT) as http:
            resp = await http.get(f"api/pets/{pet_id}/registros-saude",
                                  headers={"X-Ator-Tipo": "clinica", "X-Ator-Id": clinica_id})
    except httpx.HTTPError as e:
        raise TutorWebIndisponivel() from e
    if resp.status_code == 404:
        return []
    if resp.is_error:
        raise TutorWebIndisponivel()
    registros = resp.json()
    for r in registros:
        r["tipoRotulo"] = TIPOS.get(r["tipo"], r["tipo"])
    return registros


# ---------- documentos do tutor (ADR-006) ----------
# Só os que o tutor marcou como compartilhados. O Tutor confere o acesso da clínica no Cadastro Animal.

async def _get(caminho: str, clinica_id: str) -> httpx.Response:
    try:
        async with httpx.AsyncClient(base_url=TUTOR_WEB_URL, timeout=TIMEOUT) as http:
            return await http.get(caminho, headers={"X-Ator-Tipo": "clinica", "X-Ator-Id": clinica_id})
    except httpx.HTTPError as e:
        raise TutorWebIndisponivel() from e


async def documentos_compartilhados(pet_id: UUID, clinica_id: str) -> list[dict]:
    """Documentos que o tutor compartilhou. Lista vazia se a clínica não tiver acesso (404)."""
    resp = await _get(f"api/pets/{pet_id}/documentos", clinica_id)
    if resp.status_code == 404:
        return []
    if resp.is_error:
        raise TutorWebIndisponivel()
    return resp.json()


async def baixar_documento(pet_id: UUID, documento_id: UUID, clinica_id: str) -> tuple[str, str, bytes] | None:
    """(content_type, nome do arquivo, conteúdo). None se não existir, não estiver compartilhado ou sem acesso."""
    resp = await _get(f"api/pets/{pet_id}/documentos/{documento_id}/arquivo", clinica_id)
    if resp.status_code == 404:
        return None
    if resp.is_error:
        raise TutorWebIndisponivel()
    cabecalho = Message()
    cabecalho["content-disposition"] = resp.headers.get("content-disposition", "")
    nome = cabecalho.get_filename() or "arquivo"     # entende filename*=UTF-8''... (RFC 5987)
    return resp.headers.get("content-type", "application/octet-stream"), nome, resp.content
