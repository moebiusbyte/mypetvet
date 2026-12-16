"""Pedidos de acesso da clínica ao tutor (ADR-007).

Quem guarda os pedidos e as autorizações é o Cadastro Animal; aqui a clínica só pede,
acompanha e cancela os próprios pedidos. Quem aprova ou recusa é o tutor, no MyPetVet Tutor.
"""

from dataclasses import dataclass, field
from datetime import datetime
from uuid import UUID

from sqlalchemy.orm import Session

from app.integracoes.cadastro_animal import client
from app.modulos.cadastro import services as cadastro
from app.modulos.clinicas import services as clinicas

INDISPONIVEL = cadastro.INDISPONIVEL

SITUACOES = {
    "pendente": "Aguardando o tutor",
    "aprovado": "Aprovado",
    "recusado": "Recusado pelo tutor",
    "cancelado": "Cancelado pela clínica",
}


@dataclass
class ResultadoPedido:
    situacao: str | None = None   # "criado", "existente" ou "ja-tem-acesso"
    erro: str | None = None


@dataclass
class Pedido:
    id: UUID
    pet_id: UUID
    pedido_em: datetime
    situacao: str
    respondido_em: datetime | None

    @property
    def situacao_rotulo(self) -> str:
        return SITUACOES.get(self.situacao, self.situacao)

    @classmethod
    def do_contrato(cls, d: dict) -> "Pedido":
        return cls(id=UUID(d["id"]), pet_id=UUID(d["petId"]), pedido_em=datetime.fromisoformat(d["pedidoEm"]),
                   situacao=d["situacao"],
                   respondido_em=datetime.fromisoformat(d["respondidoEm"]) if d.get("respondidoEm") else None)


@dataclass
class ListaPedidos:
    pedidos: list[Pedido] = field(default_factory=list)
    erro: str | None = None


def _clinica_ativa(s: Session, clinica_id: str):
    clinica = clinicas.obter(s, clinica_id)
    return clinica if clinica is not None and clinica.situacao == "ativa" else None


def _uuid(texto) -> UUID | None:
    try:
        return UUID(str(texto).strip())
    except ValueError:
        return None


async def pedir(s: Session, clinica_id: str, pet_id_texto: str) -> ResultadoPedido:
    clinica = _clinica_ativa(s, clinica_id)
    if clinica is None:
        return ResultadoPedido(erro="Escolha uma clínica ativa.")
    pet_id = _uuid(pet_id_texto)
    if pet_id is None:
        return ResultadoPedido(erro="ID inválido. Use o ID MyPetVet do pet.")
    try:
        _, criado = await client.pedir_acesso(pet_id, str(clinica.id))
    except client.AcessoJaConcedido:
        return ResultadoPedido(situacao="ja-tem-acesso")
    except client.PetNaoEncontrado:
        return ResultadoPedido(erro="Nenhum pet com esse ID.")
    except client.CadastroAnimalIndisponivel:
        return ResultadoPedido(erro=INDISPONIVEL)
    except client.DadosRecusados as e:
        return ResultadoPedido(erro=str(e))
    return ResultadoPedido(situacao="criado" if criado else "existente")


async def da_clinica(s: Session, clinica_id: str) -> ListaPedidos:
    clinica = _clinica_ativa(s, clinica_id)
    if clinica is None:
        return ListaPedidos(erro="Escolha uma clínica ativa.")
    try:
        return ListaPedidos(pedidos=[Pedido.do_contrato(d) for d in await client.pedidos_da_clinica(str(clinica.id))])
    except client.CadastroAnimalIndisponivel:
        return ListaPedidos(erro=INDISPONIVEL)
    except client.DadosRecusados as e:
        return ListaPedidos(erro=str(e))


async def cancelar(s: Session, clinica_id: str, pet_id_texto: str, pedido_id_texto: str) -> str | None:
    """Devolve a mensagem de erro, ou None se cancelou."""
    clinica = _clinica_ativa(s, clinica_id)
    pet_id, pedido_id = _uuid(pet_id_texto), _uuid(pedido_id_texto)
    if clinica is None or pet_id is None or pedido_id is None:
        return "Pedido não encontrado."
    try:
        await client.cancelar_pedido(pet_id, pedido_id, str(clinica.id))
    except client.PetNaoEncontrado:
        return "Pedido não encontrado."
    except client.CadastroAnimalIndisponivel:
        return INDISPONIVEL
    except client.DadosRecusados as e:
        return str(e)
    return None
