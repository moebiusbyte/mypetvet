# mypetvet

A veterinary management platform designed to streamline clinical operations, centralize pet health records, and enable data-driven decision-making through a scalable and modular architecture.

## Aplicações

| Pasta | O que é | Tecnologia | Porta local |
| --- | --- | --- | --- |
| `cadastro-animal/` | Serviço dono do cadastro canônico do pet, da tutela e das autorizações de acesso | C# · ASP.NET Core API · EF Core | 5100 |
| `tutor-web/` | MyPetVet Tutor | C# · ASP.NET Core MVC com Areas | 5200 |
| `clinica-web/` | MyPetVet Clínica | Python · FastAPI + Jinja2 | 5300 |

Organização do código: módulo por domínio por fora, MVC + services por dentro, e um schema do PostgreSQL por aplicação (ADR-001, registrado no Notion do projeto).

## Rodar localmente

Pré-requisitos: Docker Desktop, .NET SDK 10 e Python 3.13.

```bash
# 1. Banco (uma vez: copie .env.example para .env e defina a senha)
docker compose up -d

# 2. Senha do banco para o Cadastro Animal (uma vez; fica fora do repositório)
cd cadastro-animal
dotnet user-secrets set "Postgres:Password" "<a mesma senha do .env>"

# 3. Cadastro Animal — aplica as migrações ao subir em Development
dotnet run --launch-profile http

# 4. Tutor Web (outro terminal)
cd tutor-web
dotnet run --launch-profile http

# 5. Clínica Web (outro terminal)
cd clinica-web
python -m venv .venv
.venv\Scripts\activate          # no Git Bash: source .venv/Scripts/activate
pip install -r requirements.txt
uvicorn app.main:app --port 5300 --reload
```

## Fluxo da primeira entrega (dados fictícios)

1. Abra <http://localhost:5200>, clique em **Cadastrar pet**, preencha e marque **Clínica Centro**.
2. A tela seguinte mostra o **ID MyPetVet** do pet. Copie.
3. Abra <http://localhost:5300>, escolha **Clínica Centro**, cole o ID e consulte: o cadastro aparece.
4. Troque para **Clínica Norte** e consulte de novo: **acesso negado**, porque o tutor não autorizou essa clínica.
5. `docker compose down` e `docker compose up -d` recriam o container do PostgreSQL mantendo o volume: o pet continua lá.

> A identidade é de teste: o Tutor age sempre como `tutor-demo` e a Clínica escolhe a clínica numa lista. O Cadastro Animal confia nos cabeçalhos `X-Ator-Tipo` e `X-Ator-Id`, que qualquer um pode forjar. Não use com dados reais antes de existir autenticação.

## Onde mexer nas telas

| Tela | Arquivo |
| --- | --- |
| Tutor · formulário de cadastro | `tutor-web/Areas/Pets/Views/Pets/Novo.cshtml` |
| Tutor · pet cadastrado (mostra o ID) | `tutor-web/Areas/Pets/Views/Pets/Detalhe.cshtml` |
| Tutor · layout e menu | `tutor-web/Views/Shared/_Layout.cshtml` |
| Clínica · consulta por ID | `clinica-web/app/modulos/cadastro/views/consulta.html` |
| Clínica · layout e estilos | `clinica-web/app/core/views/base.html` |
| Clínicas e tutor fictícios | `tutor-web/appsettings.json` (seção `Demo`) e `clinica-web/app/core/config.py` |
