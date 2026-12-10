"""Ponto de entrada da Clínica Web: cria o app e registra os módulos."""

from fastapi import FastAPI
from fastapi.responses import RedirectResponse

from app.modulos.cadastro.controllers import router as cadastro_router

app = FastAPI(title="MyPetVet Clínica")

# Cada módulo traz o próprio router (ADR-001). Prontuário, receituário e agenda entram aqui.
app.include_router(cadastro_router)


@app.get("/", include_in_schema=False)
async def inicio():
    return RedirectResponse("/pets/consulta")


@app.get("/saude", include_in_schema=False)
async def saude():
    return {"status": "ok"}
