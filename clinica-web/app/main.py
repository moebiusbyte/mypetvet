"""Ponto de entrada da Clínica Web: cria o app e registra os módulos."""

from fastapi import FastAPI
from fastapi.responses import RedirectResponse

from app.modulos.acesso.controllers import router as acesso_router
from app.modulos.cadastro.controllers import router as cadastro_router
from app.modulos.catalogo.controllers import api as catalogo_api
from app.modulos.catalogo.controllers import router as catalogo_router
from app.modulos.clinicas.controllers import api as clinicas_api
from app.modulos.clinicas.controllers import router as clinicas_router
from app.modulos.documentos.controllers import api as documentos_api
from app.modulos.documentos.controllers import router as documentos_router
from app.modulos.prontuario.controllers import api as prontuario_api
from app.modulos.prontuario.controllers import router as prontuario_router
from app.modulos.veterinarios.controllers import router as veterinarios_router

app = FastAPI(title="MyPetVet Clínica")

# Cada módulo traz os próprios routers (ADR-001). Receituário e vacinação não têm rotas
# próprias: receita e vacinas nascem dentro do atendimento, pelas telas do prontuário.
app.include_router(cadastro_router)
app.include_router(clinicas_router)
app.include_router(clinicas_api)
app.include_router(veterinarios_router)
app.include_router(prontuario_router)
app.include_router(prontuario_api)
app.include_router(catalogo_router)
app.include_router(catalogo_api)
app.include_router(documentos_router)
app.include_router(documentos_api)
app.include_router(acesso_router)


@app.get("/", include_in_schema=False)
async def inicio():
    return RedirectResponse("/pets/consulta")


@app.get("/saude", include_in_schema=False)
async def saude():
    return {"status": "ok"}
