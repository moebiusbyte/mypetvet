"""Cliente HTTP do Tutor Web: registros de saúde feitos pelo tutor (ADR-005).

Compartilhamento nos dois sentidos: a clínica autorizada vê, só para leitura, as vacinas,
vermífugos e medicamentos que o tutor registrou. O Tutor confere o acesso no Cadastro Animal.
"""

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
