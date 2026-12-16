"""Cliente HTTP do serviço Cadastro Animal."""

from uuid import UUID

import httpx

from app.core.config import CADASTRO_ANIMAL_URL

TIMEOUT = httpx.Timeout(5.0)


class CadastroAnimalIndisponivel(Exception):
    """O serviço não respondeu a tempo, recusou a conexão ou não conseguiu validar a clínica."""


class AcessoNegado(Exception):
    """A clínica não tem autorização vigente para este pet."""


class PetNaoEncontrado(Exception):
    pass


class MicrochipDuplicado(Exception):
    pass


class DadosRecusados(Exception):
    """O Cadastro Animal recusou os dados. `erros` traz a mensagem por campo, quando houver."""

    def __init__(self, mensagem: str, erros: dict[str, str] | None = None):
        super().__init__(mensagem)
        self.erros = erros or {}


def _headers(ator_id: str, tipo: str = "clinica") -> dict[str, str]:
    # Identidade de teste (ver cadastro-animal/Core/AtorDeTeste.cs).
    return {"X-Ator-Tipo": tipo, "X-Ator-Id": ator_id}


async def _chamar(metodo: str, caminho: str, clinica_id: str, tipo: str = "clinica", **kwargs) -> httpx.Response:
    try:
        async with httpx.AsyncClient(base_url=CADASTRO_ANIMAL_URL, timeout=TIMEOUT) as http:
            resp = await http.request(metodo, caminho, headers=_headers(clinica_id, tipo), **kwargs)
    except httpx.HTTPError as e:
        raise CadastroAnimalIndisponivel() from e
    if resp.status_code == 503 or resp.status_code >= 500:
        raise CadastroAnimalIndisponivel()
    return resp


def _detalhe(resp: httpx.Response) -> str:
    try:
        return resp.json().get("detail") or ""
    except ValueError:
        return ""


async def consultar_pet(pet_id: UUID, ator_id: str, tipo: str = "clinica") -> dict:
    """Consulta o pet como uma clínica (padrão) ou como um tutor (tipo="tutor").

    O Cadastro Animal decide o acesso: clínica autorizada ou tutor vigente.
    """
    resp = await _chamar("GET", f"pets/{pet_id}", ator_id, tipo)
    if resp.status_code == 403:
        raise AcessoNegado()
    if resp.status_code == 404:
        raise PetNaoEncontrado()
    if resp.is_error:
        raise CadastroAnimalIndisponivel()
    return resp.json()


async def buscar_pet_por_microchip(microchip: str, clinica_id: str) -> UUID | None:
    """ADR-003: conferir se o pet já existe antes de cadastrar. Devolve só o ID."""
    resp = await _chamar("GET", "pets", clinica_id, params={"microchip": microchip})
    if resp.status_code == 404:
        return None
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Busca recusada ({resp.status_code}).")
    return UUID(resp.json()["id"])


async def buscar_tutor_por_cpf(cpf: str, clinica_id: str) -> dict | None:
    resp = await _chamar("GET", "tutores", clinica_id, params={"cpf": cpf})
    if resp.status_code == 404:
        return None
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Busca recusada ({resp.status_code}).")
    return resp.json()


async def cadastrar_tutor(dados: dict, clinica_id: str) -> dict:
    """Cadastra o tutor, ou devolve o existente se o CPF já estiver cadastrado."""
    resp = await _chamar("POST", "tutores", clinica_id, json=dados)
    if resp.status_code == 400:
        # ValidationProblemDetails: {"errors": {"cpf": ["CPF inválido."], "Nome": [...]}}
        erros = {k.lower(): v[0] for k, v in (resp.json().get("errors") or {}).items()}
        raise DadosRecusados("Dados do tutor inválidos.", {f"tutor_{k}": v for k, v in erros.items()})
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Cadastro do tutor recusado ({resp.status_code}).")
    return resp.json()


async def cadastrar_pet(dados: dict, clinica_id: str) -> dict:
    resp = await _chamar("POST", "pets", clinica_id, json=dados)
    if resp.status_code == 409:
        raise MicrochipDuplicado()
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Cadastro do pet recusado ({resp.status_code}).")
    return resp.json()


# ---------- pedidos de acesso (ADR-007) ----------

class AcessoJaConcedido(Exception):
    """A clínica já tem autorização vigente para este pet."""


async def pedir_acesso(pet_id: UUID, clinica_id: str) -> tuple[dict, bool]:
    """Pede acesso ao tutor. Devolve (pedido, criado); criado=False se já havia um pendente."""
    resp = await _chamar("POST", f"pets/{pet_id}/pedidos", clinica_id)
    if resp.status_code == 409:
        raise AcessoJaConcedido()
    if resp.status_code == 404:
        raise PetNaoEncontrado()
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Pedido recusado ({resp.status_code}).")
    return resp.json(), resp.status_code == 201


async def pedidos_da_clinica(clinica_id: str) -> list[dict]:
    resp = await _chamar("GET", "pedidos", clinica_id)
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Lista recusada ({resp.status_code}).")
    return resp.json()


async def cancelar_pedido(pet_id: UUID, pedido_id: UUID, clinica_id: str) -> None:
    resp = await _chamar("POST", f"pets/{pet_id}/pedidos/{pedido_id}/cancelar", clinica_id)
    if resp.status_code == 404:
        raise PetNaoEncontrado()
    if resp.is_error:
        raise DadosRecusados(_detalhe(resp) or f"Cancelamento recusado ({resp.status_code}).")
