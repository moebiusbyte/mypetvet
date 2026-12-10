"""Regras do módulo cadastro na Clínica."""

from dataclasses import dataclass
from uuid import UUID

from app.core.config import CLINICAS_DEMO
from app.integracoes.cadastro_animal import client
from app.modulos.cadastro.models import Pet


@dataclass(frozen=True)
class ResultadoConsulta:
    pet: Pet | None = None
    erro: str | None = None


def clinica_valida(clinica_id: str) -> bool:
    return any(c.id == clinica_id for c in CLINICAS_DEMO)


async def consultar_pet(pet_id_texto: str, clinica_id: str) -> ResultadoConsulta:
    if not clinica_valida(clinica_id):
        return ResultadoConsulta(erro="Clínica desconhecida.")
    try:
        pet_id = UUID(pet_id_texto.strip())
    except ValueError:
        return ResultadoConsulta(erro="ID inválido. Cole o ID mostrado no MyPetVet Tutor.")

    try:
        dados = await client.consultar_pet(pet_id, clinica_id)
    except client.AcessoNegado:
        return ResultadoConsulta(erro="Acesso negado: o tutor não autorizou esta clínica.")
    except client.PetNaoEncontrado:
        return ResultadoConsulta(erro="Nenhum pet com esse ID.")
    except client.CadastroAnimalIndisponivel:
        return ResultadoConsulta(erro="O Cadastro Animal está indisponível. Tente novamente em instantes.")
    return ResultadoConsulta(pet=Pet.do_contrato(dados))
