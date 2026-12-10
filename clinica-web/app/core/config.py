"""Configuração da Clínica Web, lida de variáveis de ambiente com valores locais padrão."""

import os
from dataclasses import dataclass


@dataclass(frozen=True)
class ClinicaDemo:
    id: str
    nome: str


CADASTRO_ANIMAL_URL = os.getenv("CADASTRO_ANIMAL_URL", "http://localhost:5100/")

# SOMENTE DADOS FICTÍCIOS: a tela deixa escolher "como qual clínica" agir, para
# demonstrar a autorização. Substituir pela clínica do usuário autenticado
# antes de aceitar dados reais.
CLINICAS_DEMO = [
    ClinicaDemo("clinica-centro", "Clínica Centro (fictícia)"),
    ClinicaDemo("clinica-norte", "Clínica Norte (fictícia)"),
]
