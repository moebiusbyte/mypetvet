"""Regras do módulo cadastro na Clínica."""

from dataclasses import dataclass
from uuid import UUID

from sqlalchemy.orm import Session

from app.integracoes.cadastro_animal import client
from app.modulos.cadastro.models import Pet
from app.modulos.clinicas import services as clinicas


@dataclass(frozen=True)
class ResultadoConsulta:
    pet: Pet | None = None
    erro: str | None = None


def clinicas_para_agir(s: Session):
    """Clínicas ativas para o seletor "Agindo como" (identidade de teste, ADR-002).

    Usa o service público do módulo clinicas, não a tabela.
    """
    return clinicas.listar(s, situacao="ativa")


async def consultar_pet(s: Session, pet_id_texto: str, clinica_id: str) -> ResultadoConsulta:
    clinica = clinicas.obter(s, clinica_id)
    if clinica is None or clinica.situacao != "ativa":
        return ResultadoConsulta(erro="Escolha uma clínica ativa.")
    try:
        pet_id = UUID(pet_id_texto.strip())
    except ValueError:
        return ResultadoConsulta(erro="ID inválido. Cole o ID mostrado no MyPetVet Tutor.")

    try:
        dados = await client.consultar_pet(pet_id, str(clinica.id))
    except client.AcessoNegado:
        return ResultadoConsulta(erro="Acesso negado: o tutor não autorizou esta clínica.")
    except client.PetNaoEncontrado:
        return ResultadoConsulta(erro="Nenhum pet com esse ID.")
    except client.CadastroAnimalIndisponivel:
        return ResultadoConsulta(erro="O Cadastro Animal está indisponível. Tente novamente em instantes.")
    return ResultadoConsulta(pet=Pet.do_contrato(dados))
