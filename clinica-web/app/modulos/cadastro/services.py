"""Regras do módulo cadastro na Clínica: consultar pets e cadastrar pets pela clínica (ADR-003)."""

import re
from dataclasses import dataclass, field
from datetime import date
from uuid import UUID

from sqlalchemy.orm import Session

from app.integracoes.cadastro_animal import client
from app.modulos.cadastro.models import Pet
from app.modulos.clinicas import services as clinicas

INDISPONIVEL = "O Cadastro Animal está indisponível. Tente novamente em instantes."


@dataclass(frozen=True)
class ResultadoConsulta:
    pet: Pet | None = None
    erro: str | None = None
    sem_acesso: bool = False   # o pet existe, mas o tutor não autorizou: a tela oferece "Pedir acesso" (ADR-007)


@dataclass
class ResultadoMicrochip:
    pet_existente: UUID | None = None   # encontrado: a clínica deve pedir autorização ao tutor
    erro: str | None = None


@dataclass
class ResultadoCadastro:
    pet: Pet | None = None
    tutor_criado: bool = False
    erros: dict[str, str] = field(default_factory=dict)   # por campo do formulário
    erro: str | None = None                               # geral


def clinicas_para_agir(s: Session):
    """Clínicas ativas para o seletor "Agindo como" (identidade de teste).

    Usa o service público do módulo clinicas, não a tabela.
    """
    return clinicas.listar(s, situacao="ativa")


def _clinica_ativa(s: Session, clinica_id: str):
    clinica = clinicas.obter(s, clinica_id)
    return clinica if clinica is not None and clinica.situacao == "ativa" else None


async def consultar_pet(s: Session, pet_id_texto: str, clinica_id: str) -> ResultadoConsulta:
    clinica = _clinica_ativa(s, clinica_id)
    if clinica is None:
        return ResultadoConsulta(erro="Escolha uma clínica ativa.")
    try:
        pet_id = UUID(pet_id_texto.strip())
    except ValueError:
        return ResultadoConsulta(erro="ID inválido. Cole o ID mostrado no MyPetVet Tutor.")

    try:
        dados = await client.consultar_pet(pet_id, str(clinica.id))
    except client.AcessoNegado:
        return ResultadoConsulta(erro="Acesso negado: o tutor não autorizou esta clínica, ou a autorização venceu ou foi revogada.",
                                 sem_acesso=True)
    except client.PetNaoEncontrado:
        return ResultadoConsulta(erro="Nenhum pet com esse ID.")
    except client.CadastroAnimalIndisponivel:
        return ResultadoConsulta(erro=INDISPONIVEL)
    return ResultadoConsulta(pet=Pet.do_contrato(dados))


# ---------- cadastro pela clínica (ADR-003) ----------

def limpar_microchip(microchip: str | None) -> str:
    return re.sub(r"\s", "", microchip or "")


async def verificar_microchip(s: Session, clinica_id: str, microchip: str) -> ResultadoMicrochip:
    """Passo 1: antes de cadastrar, confere se já existe pet com esse microchip."""
    clinica = _clinica_ativa(s, clinica_id)
    if clinica is None:
        return ResultadoMicrochip(erro="Escolha uma clínica ativa.")
    chip = limpar_microchip(microchip)
    if not chip:
        return ResultadoMicrochip()   # sem microchip: segue direto para o formulário
    try:
        return ResultadoMicrochip(pet_existente=await client.buscar_pet_por_microchip(chip, str(clinica.id)))
    except client.CadastroAnimalIndisponivel:
        return ResultadoMicrochip(erro=INDISPONIVEL)
    except client.DadosRecusados as e:
        return ResultadoMicrochip(erro=str(e))


def _validar_form(form: dict) -> dict[str, str]:
    erros = {}
    if not form.get("tutor_cpf", "").strip():
        erros["tutor_cpf"] = "Informe o CPF do tutor."
    if not form.get("nome", "").strip():
        erros["nome"] = "Informe o nome do pet."
    if not form.get("especie", "").strip():
        erros["especie"] = "Informe a espécie."
    nasc = form.get("data_nascimento", "").strip()
    if nasc:
        try:
            if date.fromisoformat(nasc) > date.today():
                erros["data_nascimento"] = "Data no futuro."
        except ValueError:
            erros["data_nascimento"] = "Data inválida."
    return erros


async def cadastrar_pet(s: Session, clinica_id: str, form: dict) -> ResultadoCadastro:
    """Passo 2: reutiliza o tutor pelo CPF (ou cadastra) e cria o pet com acesso automático da clínica.

    Não é uma transação única entre os dois serviços: se o pet falhar depois de o
    tutor ser criado, repetir o envio é seguro, porque o tutor é reutilizado pelo CPF.
    """
    clinica = _clinica_ativa(s, clinica_id)
    if clinica is None:
        return ResultadoCadastro(erro="Escolha uma clínica ativa.")
    erros = _validar_form(form)
    if erros:
        return ResultadoCadastro(erros=erros)
    cid = str(clinica.id)

    try:
        tutor = await client.buscar_tutor_por_cpf(form["tutor_cpf"], cid)
        tutor_criado = False
        if tutor is None:
            if not form.get("tutor_nome", "").strip():
                return ResultadoCadastro(erros={"tutor_nome": "CPF novo: informe o nome do tutor."})
            r = await client.cadastrar_tutor({
                "nome": form.get("tutor_nome", "").strip(),
                "cpf": form["tutor_cpf"],
                "telefone": form.get("tutor_telefone") or None,
                "email": form.get("tutor_email") or None,
            }, cid)
            tutor, tutor_criado = r, r.get("criado", True)

        pet = await client.cadastrar_pet({
            "nome": form["nome"].strip(),
            "especie": form["especie"].strip(),
            "raca": form.get("raca") or None,
            "dataNascimento": form.get("data_nascimento") or None,
            "microchip": limpar_microchip(form.get("microchip")) or None,
            "tutorId": tutor["id"],
        }, cid)
    except client.CadastroAnimalIndisponivel:
        return ResultadoCadastro(erro=INDISPONIVEL)
    except client.MicrochipDuplicado:
        return ResultadoCadastro(erros={"microchip": "Já existe um pet com esse microchip. Peça autorização ao tutor."})
    except client.DadosRecusados as e:
        return ResultadoCadastro(erros=e.erros, erro=None if e.erros else str(e))
    return ResultadoCadastro(pet=Pet.do_contrato(pet), tutor_criado=tutor_criado)
