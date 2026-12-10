# mypetvet

A veterinary management platform designed to streamline clinical operations, centralize pet health records, and enable data-driven decision-making through a scalable and modular architecture.

## Aplicações

| Pasta | O que é | Tecnologia | Porta local |
| --- | --- | --- | --- |
| `cadastro-animal/` | Serviço dono do cadastro canônico do pet, dos tutores, da tutela e das autorizações de acesso | C# · ASP.NET Core API · EF Core | 5100 |
| `tutor-web/` | MyPetVet Tutor | C# · ASP.NET Core MVC com Areas | 5200 |
| `clinica-web/` | MyPetVet Clínica: cadastro de clínicas e veterinários, prontuário e receituário | Python · FastAPI + Jinja2 · SQLAlchemy + Alembic | 5300 |

Decisões de arquitetura (registradas no Notion do projeto):

- **ADR-001:** módulo por domínio por fora, MVC + services por dentro, e um schema do PostgreSQL por aplicação (`cadastro_animal`, `tutor`, `clinica`).
- **ADR-002:** o cadastro de clínicas é um módulo da Clínica Web, feito pelo administrador da própria clínica. O Tutor e o Cadastro Animal leem as clínicas pela API da Clínica Web.
- **ADR-003:** a clínica pode cadastrar o pet (e o tutor) para quem não usa o app. Os tutores ficam no Cadastro Animal, a clínica que cadastra recebe acesso automático ao pet e confere o microchip antes de cadastrar. No Tutor, a clínica autorizada na criação é escolhida num combo.
- **ADR-004:** prontuário e receituário são módulos da Clínica Web; o Tutor lê o histórico pela API dela. Cada clínica cadastra seus veterinários, e o atendimento é assinado por um deles. A receita sempre nasce dentro de um atendimento. Um registro salvo pode ser editado, e a versão anterior fica guardada.

### Como as aplicações conversam

```mermaid
flowchart LR
  TW["Tutor Web :5200"] -->|"cria, lista e consulta pets"| CA["Cadastro Animal :5100"]
  TW -->|"lista clínicas ativas e lê o histórico clínico"| CW["Clínica Web :5300"]
  CW -->|"busca microchip, cadastra tutor e pet, confere acesso ao pet"| CA
  CA -->|"valida clínica"| CW
  CA --> PG[("PostgreSQL · cadastro_animal")]
  CW --> PG2[("PostgreSQL · clinica")]
```

| De → para | Chamada | Para quê |
| --- | --- | --- |
| Tutor → Cadastro Animal | `POST /pets`, `GET /pets/meus`, `GET /pets/{id}` | Cadastrar o pet, listar "meus pets" e ver o cadastro |
| Tutor → Cadastro Animal | `GET /demo/tutores` (só em Development) | Montar o seletor "Agindo como" |
| Tutor → Clínica Web | `GET /api/clinicas?situacao=ativa` | Montar o combo de clínicas que o tutor pode autorizar |
| Clínica Web → Cadastro Animal | `GET /pets?microchip=...` | Conferir se o pet já existe antes de cadastrar (devolve só o ID) |
| Clínica Web → Cadastro Animal | `GET /tutores?cpf=...`, `POST /tutores` | Achar o tutor pelo CPF ou cadastrá-lo |
| Clínica Web → Cadastro Animal | `POST /pets` | Cadastrar o pet pela clínica, com acesso automático para ela |
| Tutor → Clínica Web | `GET /api/pets/{id}/historico` | Histórico clínico do pet (atendimentos e receitas), na página do pet |
| Clínica Web → Cadastro Animal | `GET /pets/{id}` | Consultar um pet (só com autorização). Também confere o acesso antes de abrir o prontuário e, com a identidade do tutor, antes de entregar o histórico ao Tutor |
| Cadastro Animal → Clínica Web | `GET /api/clinicas/{id}` | Conferir que a clínica existe e está ativa |

Todas as chamadas têm timeout de 5 segundos. Se a Clínica Web estiver fora do ar, o Tutor ainda cadastra pets, mas não consegue autorizar clínicas naquele momento; e as clínicas não conseguem cadastrar pets nem tutores, porque o Cadastro Animal não tem como confirmar a clínica. A página do pet no Tutor continua abrindo, com um aviso no lugar do histórico clínico. Se o Cadastro Animal estiver fora, a clínica não abre prontuários, porque não tem como confirmar o acesso ao pet.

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

### Clínicas

1. Abra <http://localhost:5300/clinicas> e cadastre duas clínicas, por exemplo **Clínica Centro** (Campinas/SP) e **Clínica Norte** (Ribeirão Preto/SP). CNPJs válidos para teste: `11.222.333/0001-81` e `12.ABC.345/01DE-35` (formato alfanumérico).

### Pet cadastrado pela clínica (tutor que não usa o app)

2. Em **Cadastrar pet** na Clínica Web, escolha **Clínica Centro** em "Agindo como" e informe um microchip, por exemplo `985112000009999`. Se esse microchip já existir, a tela avisa e mostra o ID: peça ao tutor para autorizar a clínica em vez de cadastrar de novo.
3. Preencha o tutor (CPF de teste `111.444.777-35`, nome e telefone) e o pet. Ao cadastrar, a Clínica Centro já vê o pet, porque recebeu acesso automático.
4. Cadastre outro pet com o **mesmo CPF**: o tutor existente é reutilizado, sem precisar repetir nome e contato.
5. Consulte o pet como **Clínica Norte**: **acesso negado**.

### Pet cadastrado pelo tutor

6. Abra <http://localhost:5200>, escolha o tutor em **Agindo como** (o tutor criado pela clínica aparece na lista) e veja **Meus pets**: os pets cadastrados pela clínica estão lá.
7. Em **Cadastrar pet**, escolha **Clínica Centro** no combo de clínica autorizada. A tela seguinte mostra o **ID MyPetVet**.
8. Na Clínica Web, consulte esse ID como **Clínica Centro** (aparece) e como **Clínica Norte** (acesso negado).

### Prontuário e receituário

9. Em **Veterinários**, como **Clínica Centro**, cadastre dois veterinários (por exemplo Dra. Paula Lima, CRMV-SP 12345, e Dr. Marcos Reis, CRMV-SP 54321). O mesmo CRMV não se repete na mesma clínica.
10. Em **Prontuário**, abra um pet ao qual a Clínica Centro tem acesso (ou clique em **Abrir prontuário** na consulta) e registre um **novo atendimento** com receita. Linhas da receita em branco são ignoradas.
11. Abra o atendimento e clique em **Editar**: escolha quem está editando, corrija o peso e acrescente um medicamento. O atendimento passa para a versão 2, e em **Versões anteriores** aparecem o peso antigo, quem alterou e quando.
12. Abra o mesmo prontuário como **Clínica Norte**: **acesso negado**. Se ela tiver acesso, vê o histórico consolidado, mas não consegue editar o atendimento da Clínica Centro.
13. No Tutor, como o tutor do pet, abra o pet: a seção **Histórico clínico** mostra o atendimento (marcado como "editado") e a receita.

### Outros

14. Em **Clínicas**, desative a Clínica Norte: ela some do combo do Tutor e do "Agindo como", mas continua cadastrada e pode ser reativada.
15. `docker compose down` e `docker compose up -d` recriam o container do PostgreSQL mantendo o volume: os dados continuam lá.

> **Identidade de teste.** No Tutor você escolhe "como qual tutor" agir (guardado num cookie), e na Clínica "como qual clínica". O cadastro de clínicas não exige login. O Cadastro Animal confia nos cabeçalhos `X-Ator-Tipo` e `X-Ator-Id`, que qualquer um pode forjar, e a lista `/demo/tutores` só existe em Development. Não use com dados reais antes de existir autenticação.

## Regras

### Cadastro de clínicas

- Obrigatórios: nome fantasia, CNPJ, cidade, UF e pelo menos um entre telefone e e-mail.
- CNPJ único, com os dígitos verificadores validados. Aceita o formato numérico e o alfanumérico da Receita.
- Toda clínica nasce **ativa**. Uma clínica **inativa** não aparece para os tutores nem pode receber novas autorizações, mas o registro é mantido.

### Tutores e pets

- Tutor: nome, CPF (obrigatório, único e validado) e pelo menos um entre telefone e e-mail. Se o CPF já existir, o tutor existente é reutilizado.
- Todo pet tem exatamente um tutor vigente. O histórico de tutela nunca é apagado (excluir um tutor é bloqueado pelo banco).
- Um microchip identifica no máximo um pet. Pets sem microchip ainda podem ser duplicados (regra de deduplicação no backlog).
- Pet cadastrado pela clínica: a clínica recebe acesso automático (registrado como `automatica:cadastro-pela-clinica`). Pet cadastrado pelo tutor: só a clínica escolhida no combo recebe acesso.
- O tutor vê só os próprios pets; a clínica vê só os pets aos quais tem acesso.

### Prontuário e receituário

- Veterinário: nome e CRMV (número e UF), da própria clínica. O CRMV é único dentro da clínica, e o mesmo veterinário pode ser cadastrado em outra clínica. Um veterinário inativo não assina novos atendimentos, mas continua como autor dos antigos.
- Atendimento: obrigatórios veterinário ativo da clínica, data (não pode estar no futuro) e motivo. Peso em kg (maior que 0) e temperatura entre 30 e 45 °C, ambos opcionais. Também tem anamnese, diagnóstico e conduta.
- Só registra, vê ou edita quem tem acesso ao pet no Cadastro Animal. A clínica autorizada vê o histórico **consolidado**, de todas as clínicas. O tutor vigente vê tudo no Tutor.
- Receita: sempre dentro de um atendimento e gravada junto com ele. Cada item tem medicamento (texto livre), dose e frequência obrigatórios, e via, duração e observações opcionais.
- Edição: só a clínica que registrou edita. Cada edição grava a versão anterior (atendimento e receita, separadamente), com data e quem editou. Salvar sem mudanças não cria versão, e duas edições ao mesmo tempo não se sobrepõem: a segunda é recusada. Uma receita emitida não pode ficar sem itens.

## Onde mexer

| O quê | Arquivo |
| --- | --- |
| Tutor · "Agindo como" (início) | `tutor-web/Views/Home/Index.cshtml` |
| Tutor · meus pets | `tutor-web/Areas/Pets/Views/Pets/Index.cshtml` |
| Tutor · formulário de cadastro do pet (combo de clínica) | `tutor-web/Areas/Pets/Views/Pets/Novo.cshtml` |
| Tutor · detalhe do pet (ID e histórico clínico) | `tutor-web/Areas/Pets/Views/Pets/Detalhe.cshtml` |
| Tutor · layout e menu | `tutor-web/Views/Shared/_Layout.cshtml` |
| Clínica · cadastrar pet (microchip, tutor e pet) | `clinica-web/app/modulos/cadastro/views/novo.html` |
| Clínica · regras do cadastro de pet | `clinica-web/app/modulos/cadastro/services.py` |
| Clínica · consulta de pet por ID | `clinica-web/app/modulos/cadastro/views/consulta.html` |
| Clínica · lista de clínicas | `clinica-web/app/modulos/clinicas/views/lista.html` |
| Clínica · formulário de clínica | `clinica-web/app/modulos/clinicas/views/nova.html` |
| Clínica · regras e validações de clínica (CNPJ etc.) | `clinica-web/app/modulos/clinicas/services.py` |
| Clínica · tabela `clinicas` | `clinica-web/app/modulos/clinicas/models.py` |
| Clínica · veterinários (tela e regras) | `clinica-web/app/modulos/veterinarios/views/lista.html` e `services.py` |
| Clínica · prontuário do pet (histórico) | `clinica-web/app/modulos/prontuario/views/pet.html` |
| Clínica · formulário de atendimento (novo e edição) | `clinica-web/app/modulos/prontuario/views/form.html` |
| Clínica · detalhe do atendimento e versões | `clinica-web/app/modulos/prontuario/views/atendimento.html` |
| Clínica · regras do prontuário (acesso, edição, versões) | `clinica-web/app/modulos/prontuario/services.py` |
| Clínica · itens da receita (campos e tabela) | `clinica-web/app/modulos/receituario/views/_macros.html` |
| Clínica · regras da receita | `clinica-web/app/modulos/receituario/services.py` |
| Clínica · contrato JSON do histórico para o Tutor | `clinica-web/app/modulos/prontuario/contratos.py` |
| Clínica · layout, menu e estilos | `clinica-web/app/core/views/base.html` |
| Cadastro Animal · regras de tutor (CPF, reutilização) | `cadastro-animal/Modulos/Tutores/Services/TutorService.cs` |
| Cadastro Animal · regras de pet (tutor x clínica, acesso automático) | `cadastro-animal/Modulos/Pets/Services/PetService.cs` |
| Endereços entre as aplicações | `appsettings.json` de cada projeto C# e `clinica-web/app/core/config.py` |
