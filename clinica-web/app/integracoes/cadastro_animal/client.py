"""Cliente HTTP do serviço Cadastro Animal."""

from uuid import UUID

import httpx

from app.core.config import CADASTRO_ANIMAL_URL

TIMEOUT = httpx.Timeout(5.0)


class CadastroAnimalIndisponivel(Exception):
    """O serviço não respondeu a tempo ou recusou a conexão."""


class AcessoNegado(Exception):
    """A clínica não tem autorização vigente para este pet."""


class PetNaoEncontrado(Exception):
    pass


async def consultar_pet(pet_id: UUID, clinica_id: str) -> dict:
    # Identidade de teste (ver cadastro-animal/Core/AtorDeTeste.cs).
    headers = {"X-Ator-Tipo": "clinica", "X-Ator-Id": clinica_id}
    try:
        async with httpx.AsyncClient(base_url=CADASTRO_ANIMAL_URL, timeout=TIMEOUT) as http:
            resp = await http.get(f"pets/{pet_id}", headers=headers)
    except httpx.HTTPError as e:
        raise CadastroAnimalIndisponivel() from e

    if resp.status_code == 403:
        raise AcessoNegado()
    if resp.status_code == 404:
        raise PetNaoEncontrado()
    if resp.is_error:
        raise CadastroAnimalIndisponivel()
    return resp.json()
