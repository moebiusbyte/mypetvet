# mypetvet

A veterinary management platform designed to streamline clinical operations, centralize pet health records, and enable data-driven decision-making through a scalable and modular architecture.

## Aplicações

| Pasta | O que é | Tecnologia | Porta local |
| --- | --- | --- | --- |
| `cadastro-animal/` | Serviço dono do cadastro canônico do pet, da tutela e das autorizações de acesso | C# · ASP.NET Core API · EF Core | 5100 |
| `tutor-web/` | MyPetVet Tutor | C# · ASP.NET Core MVC com Areas | 5200 |
| `clinica-web/` | MyPetVet Clínica, incluindo o cadastro de clínicas | Python · FastAPI + Jinja2 · SQLAlchemy + Alembic | 5300 |

Decisões de arquitetura (registradas no Notion do projeto):

- **ADR-001:** módulo por domínio por fora, MVC + services por dentro, e um schema do PostgreSQL por aplicação (`cadastro_animal`, `tutor`, `clinica`).
- **ADR-002:** o cadastro de clínicas é um módulo da Clínica Web, feito pelo administrador da própria clínica. O Tutor e o Cadastro Animal leem as clínicas pela API da Clínica Web.

### Como as aplicações conversam

```mermaid
flowchart LR
  TW["Tutor Web :5200"] -->|"cria e consulta pet"| CA["Cadastro Animal :5100"]
  TW -->|"lista clínicas ativas"| CW["Clínica Web :5300"]
  CW -->|"consulta pet autorizada"| CA
  CA -->|"valida clínica ao autorizar"| CW
  CA --> PG[("PostgreSQL · cadastro_animal")]
  CW --> PG2[("PostgreSQL · clinica")]
```

| De → para | Chamada | Para quê |
| --- | --- | --- |
| Tutor → Cadastro Animal | `POST /pets`, `GET /pets/{id}` | Cadastrar o pet e ver o cadastro |
| Tutor → Clínica Web | `GET /api/clinicas?situacao=ativa` | Montar a lista de clínicas que o tutor pode autorizar |
| Clínica Web → Cadastro Animal | `GET /pets/{id}` | Consultar um pet (só com autorização do tutor) |
| Cadastro Animal → Clínica Web | `GET /api/clinicas/{id}` | Conferir que a clínica existe e está ativa antes de gravar a autorização |

Todas as chamadas têm timeout de 5 segundos. Se a Clínica Web estiver fora do ar, o Tutor ainda cadastra pets, mas não consegue autorizar clínicas naquele momento.

## Rodar localmente

Pré-requisitos: Docker Desktop, .NET SDK 10 e Python 3.13.

```bash
# 1. Banco (uma vez: copie .env.example para .env e defina a senha)
docker compose up -d

# 2. Senha do banco para o Cadastro Animal (uma vez; fica fora do repositório)
cd cadastro-animal
dotnet user-secrets set "Postgres:Password" "<a mesma senha do .env>"

# 3. Cadastro Animal — aplica as próprias migrações ao subir em Development
dotnet run --launch-profile http

# 4. Clínica Web (outro terminal) — lê a senha do .env da raiz
cd clinica-web
python -m venv .venv
.venv\Scripts\activate          # no Git Bash: source .venv/Scripts/activate
pip install -r requirements.txt
alembic upgrade head            # cria/atualiza o schema clinica
uvicorn app.main:app --port 5300 --reload

# 5. Tutor Web (outro terminal)
cd tutor-web
dotnet run --launch-profile http
```

### Migrações

| Aplicação | Criar migração depois de mudar um model | Aplicar |
| --- | --- | --- |
| Cadastro Animal | `dotnet ef migrations add NomeDaMudanca -o Data/Migrations` | automático ao subir em Development (ou `dotnet ef database update`) |
| Clínica Web | `alembic revision --autogenerate -m "nome da mudança"` | `alembic upgrade head` |

## Fluxo de teste (dados fictícios)

1. Abra <http://localhost:5300/clinicas> e cadastre duas clínicas, por exemplo **Clínica Centro** (Campinas/SP) e **Clínica Norte** (Ribeirão Preto/SP). CNPJs válidos para teste: `11.222.333/0001-81` e `12.ABC.345/01DE-35` (formato alfanumérico).
2. Abra <http://localhost:5200>, clique em **Cadastrar pet**, preencha e marque **Clínica Centro** na lista de clínicas.
3. A tela seguinte mostra o **ID MyPetVet** do pet. Copie.
4. Em <http://localhost:5300>, escolha **Clínica Centro** em "Agindo como", cole o ID e consulte: o cadastro aparece.
5. Troque para **Clínica Norte** e consulte de novo: **acesso negado**, porque o tutor não autorizou essa clínica.
6. Em **Clínicas**, desative a Clínica Norte: ela some da lista do Tutor e do "Agindo como", mas continua cadastrada e pode ser reativada.
7. `docker compose down` e `docker compose up -d` recriam o container do PostgreSQL mantendo o volume: os dados continuam lá.

> **Identidade de teste.** O Tutor age sempre como `tutor-demo`, e na Clínica você escolhe "como qual clínica" agir. O cadastro de clínicas não exige login. O Cadastro Animal confia nos cabeçalhos `X-Ator-Tipo` e `X-Ator-Id`, que qualquer um pode forjar. Não use com dados reais antes de existir autenticação.

### Regras do cadastro de clínicas

- Obrigatórios: nome fantasia, CNPJ, cidade, UF e pelo menos um entre telefone e e-mail.
- CNPJ único, com os dígitos verificadores validados. Aceita o formato numérico e o alfanumérico da Receita.
- Toda clínica nasce **ativa**. Uma clínica **inativa** não aparece para os tutores nem pode receber novas autorizações, mas o registro é mantido.

## Onde mexer

| O quê | Arquivo |
| --- | --- |
| Tutor · formulário de cadastro do pet | `tutor-web/Areas/Pets/Views/Pets/Novo.cshtml` |
| Tutor · pet cadastrado (mostra o ID) | `tutor-web/Areas/Pets/Views/Pets/Detalhe.cshtml` |
| Tutor · layout e menu | `tutor-web/Views/Shared/_Layout.cshtml` |
| Clínica · consulta de pet por ID | `clinica-web/app/modulos/cadastro/views/consulta.html` |
| Clínica · lista de clínicas | `clinica-web/app/modulos/clinicas/views/lista.html` |
| Clínica · formulário de clínica | `clinica-web/app/modulos/clinicas/views/nova.html` |
| Clínica · regras e validações (CNPJ etc.) | `clinica-web/app/modulos/clinicas/services.py` |
| Clínica · tabela `clinicas` | `clinica-web/app/modulos/clinicas/models.py` |
| Clínica · layout, menu e estilos | `clinica-web/app/core/views/base.html` |
| Tutor fictício | `tutor-web/appsettings.json` (seção `Demo`) |
| Endereços entre as aplicações | `appsettings.json` de cada projeto C# e `clinica-web/app/core/config.py` |
