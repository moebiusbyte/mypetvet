"""Models do módulo cadastro.

A Clínica não grava pets nem tutores: o cadastro canônico pertence ao serviço
Cadastro Animal (ADR-003). Aqui fica só a forma como a clínica enxerga um pet.
"""

from dataclasses import dataclass
from datetime import date
from uuid import UUID


@dataclass(frozen=True)
class Pet:
    id: UUID
    nome: str
    especie: str
    raca: str | None
    data_nascimento: date | None
    microchip: str | None
    tutor_nome: str | None

    @classmethod
    def do_contrato(cls, d: dict) -> "Pet":
        nasc = d.get("dataNascimento")
        return cls(
            id=UUID(d["id"]),
            nome=d["nome"],
            especie=d["especie"],
            raca=d.get("raca"),
            data_nascimento=date.fromisoformat(nasc) if nasc else None,
            microchip=d.get("microchip"),
            tutor_nome=d.get("tutorVigenteNome"),
        )
