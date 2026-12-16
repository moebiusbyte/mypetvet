# mypetvet

A veterinary management platform designed to streamline clinical operations, centralize pet health records, and enable data-driven decision-making through a scalable and modular architecture.

## Aplicações

| Pasta | O que é | Tecnologia | Porta local |
| --- | --- | --- | --- |
| `cadastro-animal/` | Serviço dono do cadastro canônico do pet, dos tutores, da tutela e das autorizações de acesso | C# · ASP.NET Core API · EF Core | 5100 |
| `tutor-web/` | MyPetVet Tutor: pets, clínicas com acesso e pedidos de acesso, saúde (vacinas, vermífugos e medicamentos) e exames e documentos | C# · ASP.NET Core MVC com Areas · EF Core | 5200 |
| `clinica-web/` | MyPetVet Clínica: cadastro de clínicas e veterinários, catálogo de vacinas e medicamentos, prontuário, receituário, vacinas aplicadas, documentos enviados pela clínica e pedidos de acesso aos tutores | Python · FastAPI + Jinja2 · SQLAlchemy + Alembic | 5300 |

Decisões de arquitetura (registradas no Notion do projeto):

- **ADR-001:** módulo por domínio por fora, MVC + services por dentro, e um schema do PostgreSQL por aplicação (`cadastro_animal`, `tutor`, `clinica`).
- **ADR-002:** o cadastro de clínicas é um módulo da Clínica Web, feito pelo administrador da própria clínica. O Tutor e o Cadastro Animal leem as clínicas pela API da Clínica Web.
- **ADR-003:** a clínica pode cadastrar o pet (e o tutor) para quem não usa o app. Os tutores ficam no Cadastro Animal, a clínica que cadastra recebe acesso automático ao pet e confere o microchip antes de cadastrar. No Tutor, a clínica autorizada na criação é escolhida num combo.
- **ADR-004:** prontuário e receituário são módulos da Clínica Web; o Tutor lê o histórico pela API dela. Cada clínica cadastra seus veterinários, e o atendimento é assinado por um deles. A receita sempre nasce dentro de um atendimento. Um registro salvo pode ser editado, e a versão anterior fica guardada.
- **ADR-005:** vacinas e medicamentos ficam nos dois produtos, cada um com os seus. A clínica registra as vacinas que aplicou, dentro do atendimento. O tutor registra o que fez fora (Area Saude do Tutor, primeiras tabelas do schema `tutor`). Os dois lados veem tudo. Um catálogo único da plataforma, na Clínica Web e mantido pelas clínicas, é obrigatório em todos os formulários, inclusive na receita. Na receita, o tutor pode clicar em "Adicionar aos meus medicamentos". Não há lembretes no MVP.
- **ADR-006:** exames e documentos ficam nos dois produtos, cada um com os seus: o tutor envia na Area Documentos do Tutor, e a clínica envia na página do pet no prontuário. Cada documento é um arquivo com tipo (exame, laudo, atestado ou outro), data e descrição, sem valores estruturados. Os arquivos ficam no próprio PostgreSQL, no schema de quem enviou. A clínica autorizada só vê os documentos que o tutor marcar como compartilhados.
- **ADR-007:** a clínica pede acesso ao pet e o tutor vigente aprova ou recusa; o tutor também autoriza e revoga direto, na página **Clínicas com acesso** do Tutor. A autorização pode ter prazo (7, 30 ou 90 dias), e vencido o prazo o acesso cai sozinho. Pedidos e autorizações ficam no Cadastro Animal. A troca de tutor ficou fora do MVP (backlog).

### Como as aplicações conversam

```mermaid
flowchart LR
  TW["Tutor Web :5200"] -->|"cria, lista e consulta pets; autoriza, revoga e responde pedidos de acesso"| CA["Cadastro Animal :5100"]
  TW -->|"lista clínicas, lê histórico clínico, catálogo e documentos das clínicas"| CW["Clínica Web :5300"]
  CW -->|"busca microchip, cadastra tutor e pet, confere acesso, pede acesso"| CA
  CA -->|"valida clínica"| CW
  CW -->|"lê registros de saúde e documentos compartilhados do tutor"| TW
  CA --> PG[("PostgreSQL · cadastro_animal")]
  CW --> PG2[("PostgreSQL · clinica")]
  TW --> PG3[("PostgreSQL · tutor")]
```

| De → para | Chamada | Para quê |
| --- | --- | --- |
| Tutor → Cadastro Animal | `POST /pets`, `GET /pets/meus`, `GET /pets/{id}` | Cadastrar o pet, listar "meus pets" e ver o cadastro |
| Tutor → Cadastro Animal | `GET /demo/tutores` (só em Development) | Montar o seletor "Agindo como" |
| Tutor → Clínica Web | `GET /api/clinicas?situacao=ativa` | Montar o combo de clínicas que o tutor pode autorizar |
| Tutor → Clínica Web | `GET /api/catalogo?tipo=...&situacao=ativo`, `GET /api/catalogo/{id}` | Combo de vacinas, vermífugos e medicamentos e conferência do item antes de gravar |
| Tutor → Cadastro Animal | `GET /pets/{id}` com a identidade da clínica | Conferir se a clínica que pede os registros de saúde tem acesso ao pet |
| Clínica Web → Tutor | `GET /api/pets/{id}/registros-saude` | Mostrar no prontuário, só para leitura, o que o tutor registrou |
| Clínica Web → Tutor | `GET /api/pets/{id}/documentos`, `GET /api/pets/{id}/documentos/{doc}/arquivo` | Listar e baixar, no prontuário, os documentos que o tutor compartilhou (só os compartilhados) |
| Tutor → Clínica Web | `GET /api/pets/{id}/documentos`, `GET /api/pets/{id}/documentos/{doc}/arquivo` | Listar e baixar, na página Documentos, os documentos enviados pelas clínicas |
| Clínica Web → Cadastro Animal | `GET /pets?microchip=...` | Conferir se o pet já existe antes de cadastrar (devolve só o ID) |
| Clínica Web → Cadastro Animal | `GET /tutores?cpf=...`, `POST /tutores` | Achar o tutor pelo CPF ou cadastrá-lo |
| Clínica Web → Cadastro Animal | `POST /pets` | Cadastrar o pet pela clínica, com acesso automático para ela |
| Tutor → Clínica Web | `GET /api/pets/{id}/historico` | Histórico clínico do pet (atendimentos e receitas), na página do pet |
| Clínica Web → Cadastro Animal | `GET /pets/{id}` | Consultar um pet (só com autorização). Também confere o acesso antes de abrir o prontuário e, com a identidade do tutor, antes de entregar o histórico ao Tutor |
| Cadastro Animal → Clínica Web | `GET /api/clinicas/{id}` | Conferir que a clínica existe e está ativa |
| Tutor → Cadastro Animal | `GET /pets/{id}/autorizacoes`, `POST /pets/{id}/autorizacoes`, `POST /pets/{id}/autorizacoes/{aut}/revogar` | Ver, autorizar (ou renovar) e revogar as clínicas com acesso (ADR-007) |
| Tutor → Cadastro Animal | `GET /pets/{id}/pedidos`, `GET /pedidos?situacao=pendente`, `POST /pets/{id}/pedidos/{ped}/aprovar`, `.../recusar` | Ver e responder os pedidos de acesso; aviso de pedidos na lista de pets |
| Tutor → Clínica Web | `GET /api/clinicas` | Nomes das clínicas, inclusive inativas, na página Clínicas com acesso |
| Clínica Web → Cadastro Animal | `POST /pets/{id}/pedidos`, `GET /pedidos`, `POST /pets/{id}/pedidos/{ped}/cancelar` | Pedir acesso ao tutor, acompanhar e cancelar os próprios pedidos |

Todas as chamadas têm timeout de 5 segundos. Se a Clínica Web estiver fora do ar, o Tutor ainda cadastra pets, mas não consegue autorizar clínicas naquele momento; e as clínicas não conseguem cadastrar pets nem tutores, porque o Cadastro Animal não tem como confirmar a clínica. A página do pet no Tutor continua abrindo, com um aviso no lugar do histórico clínico. Se o Cadastro Animal estiver fora, a clínica não abre prontuários, porque não tem como confirmar o acesso ao pet. Com a Clínica Web fora, a página Saúde do Tutor mostra só os registros do tutor, com um aviso, e não é possível registrar nada novo, porque o catálogo fica na Clínica Web. Com o Tutor fora, o prontuário abre normalmente, com um aviso no lugar dos registros do tutor e dos documentos compartilhados por ele. Com a Clínica Web fora, a página Documentos do Tutor mostra os documentos do tutor, com um aviso no lugar dos documentos das clínicas. Os arquivos são sempre baixados pelo backend de quem os guarda, que confere o acesso ao pet antes de entregá-los. Com a Clínica Web fora, a página Clínicas com acesso do Tutor abre com os nomes das clínicas como ID e sem poder autorizar uma clínica nova; aprovar um pedido também falha, porque o Cadastro Animal confere se a clínica está ativa. Com o Cadastro Animal fora, nem o tutor gerencia o acesso nem a clínica pede.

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

# 5. Tutor Web (outro terminal) — a mesma senha, uma vez; aplica as próprias migrações ao subir
cd tutor-web
dotnet user-secrets set "Postgres:Password" "<a mesma senha do .env>"
dotnet run --launch-profile http
```

### Migrações

| Aplicação | Criar migração depois de mudar um model | Aplicar |
| --- | --- | --- |
| Cadastro Animal | `dotnet ef migrations add NomeDaMudanca -o Data/Migrations` | automático ao subir em Development (ou `dotnet ef database update`) |
| Clínica Web | `alembic revision --autogenerate -m "nome da mudança"` | `alembic upgrade head` |
| Tutor Web | `dotnet ef migrations add NomeDaMudanca -o Data/Migrations` | automático ao subir em Development (ou `dotnet ef database update`) |

## Fluxo de teste (dados fictícios)

### Clínicas

1. Abra <http://localhost:5300/clinicas> e cadastre duas clínicas, por exemplo **Clínica Centro** (Campinas/SP) e **Clínica Norte** (Ribeirão Preto/SP). CNPJs válidos para teste: `11.222.333/0001-81` e `12.ABC.345/01DE-35` (formato alfanumérico).

### Pet cadastrado pela clínica (tutor que não usa o app)

2. Em **Cadastrar pet** na Clínica Web, escolha **Clínica Centro** em "Agindo como" e informe um microchip, por exemplo `985112000009999`. Se esse microchip já existir, a tela avisa, mostra o ID e oferece **Pedir acesso ao tutor**, em vez de cadastrar de novo.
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

### Vacinas e medicamentos

14. Em **Catálogo** na Clínica Web, cadastre alguns itens, por exemplo as vacinas **Antirrábica** e **V10**, o vermífugo **Drontal Plus** e o medicamento **Otomax**. O mesmo nome não se repete dentro do tipo, sem diferenciar maiúsculas. Desativar um item tira ele dos combos.
15. No prontuário, registre um atendimento com **vacinas aplicadas** (lote e próxima dose são opcionais) e uma receita, ambas escolhidas no catálogo.
16. No Tutor, abra o pet e clique em **Saúde**: a vacina da clínica aparece com a clínica e o veterinário. Registre uma vacina tomada numa campanha, um vermífugo e um medicamento sem data de fim (fica em **Medicamentos em uso**).
17. Na página do pet, em **Histórico clínico**, clique em **Adicionar aos meus medicamentos** num item da receita. O formulário vem preenchido e, se o item for um vermífugo, abre na aba Vermífugo.
18. Volte ao prontuário na Clínica Web: a seção **Registrado pelo tutor** mostra o que o tutor registrou.
19. No Tutor, **Remover** um registro seu tira ele da lista. O registro continua guardado no banco como removido.

### Exames e documentos

20. No prontuário da Clínica Web, em **Exames e documentos**, clique em **Enviar documento** e envie um laudo em PDF. Um arquivo que não seja PDF, JPEG ou PNG é recusado, mesmo com a extensão `.pdf`.
21. No Tutor, abra o pet e clique em **Exames e documentos**: o laudo aparece em **Enviados pelas clínicas** e pode ser baixado. Envie dois documentos, um sem e outro com **Compartilhar com as clínicas autorizadas** marcado.
22. Volte ao prontuário: em **Compartilhados pelo tutor** aparece só o documento marcado. No Tutor, clique em **Compartilhar** no outro: ele passa a aparecer para a clínica. **Parar de compartilhar** tira ele de novo.
23. **Remover**, no Tutor ou na clínica autora, tira o documento das listas. O documento e o arquivo continuam guardados como removidos.

### Vínculo e autorização (troca de clínica)

24. No prontuário da Clínica Web, como **Clínica Norte**, abra um pet sem acesso: além de **acesso negado**, aparece **Pedir acesso ao tutor**. Clique: o pedido aparece em **Pedidos de acesso** como "Aguardando o tutor". Pedir de novo não duplica.
25. No Tutor, **Meus pets** avisa do pedido. Abra o pet e clique em **Clínicas com acesso**: aprove o pedido da Clínica Norte com prazo de **7 dias**. A Clínica Norte passa a abrir o prontuário e vê o histórico consolidado, inclusive os atendimentos e documentos da Clínica Centro.
26. Troca de clínica: na mesma página, clique em **Revogar** na Clínica Centro. Ela volta a ter **acesso negado**, e os registros que ela fez continuam no histórico, visíveis para o tutor e para a Clínica Norte.
27. **Autorizar uma clínica** de novo (por exemplo para mudar o prazo) substitui a autorização anterior, que fica no **Histórico** como "Renovada". Uma autorização vencida também aparece no histórico, como "Vencida".
28. Peça acesso de novo como Clínica Centro e **Recuse** no Tutor; ou **Cancele** o pedido na Clínica Web, em **Pedidos de acesso**. As duas respostas ficam no histórico.

### Outros

29. Em **Clínicas**, desative a Clínica Norte: ela some do combo do Tutor e do "Agindo como", mas continua cadastrada e pode ser reativada.
30. `docker compose down` e `docker compose up -d` recriam o container do PostgreSQL mantendo o volume: os dados continuam lá.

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
- Vacinas aplicadas pela clínica: dentro do atendimento, assinadas pelo veterinário do atendimento. Vacina do catálogo, lote e próxima dose opcionais (a próxima dose tem que ser depois do atendimento). Edição com versões, como a receita.
- Edição: só a clínica que registrou edita. Cada edição grava a versão anterior (atendimento e receita, separadamente), com data e quem editou. Salvar sem mudanças não cria versão, e duas edições ao mesmo tempo não se sobrepõem: a segunda é recusada. Uma receita emitida não pode ficar sem itens.

### Catálogo e registros do tutor

- Catálogo: tipo (vacina, vermífugo ou medicamento), nome único dentro do tipo e situação. Único para toda a plataforma, mantido pelas clínicas, sem login nesta etapa. Um item inativo some dos combos, mas continua nos registros antigos.
- O catálogo é obrigatório: receita (medicamento ou vermífugo), vacinas aplicadas e registros do tutor só aceitam itens ativos do tipo certo. Cada registro guarda o nome como era no momento. Receitas antigas, de antes do catálogo, continuam em texto livre. Para editá-las, é preciso trocar os itens por itens do catálogo.
- Registro do tutor: item do catálogo e data (não pode estar no futuro). Por tipo: vacina tem local, lote e próxima dose; vermífugo tem dose e próxima dose; medicamento tem dose, frequência (obrigatórias) e data de fim. Sem data de fim, ou com data de fim a partir de hoje, o medicamento está **em uso**.
- A próxima dose é só informativa: o MVP não envia lembretes.
- O tutor remove só o que ele mesmo registrou, e o registro fica guardado como removido. Não há edição no MVP: para corrigir, remova e registre de novo.
- A clínica autorizada vê os registros do tutor, só para leitura. O tutor vigente vê as vacinas da clínica e os próprios registros juntos.

### Exames e documentos

- Documento: tipo (exame, laudo, atestado ou outro), data (não pode estar no futuro), descrição e arquivo, todos obrigatórios.
- Arquivo: PDF, JPEG ou PNG, até 10 MB. O tipo é conferido pelos primeiros bytes do arquivo, não pela extensão. O nome guardado é só o nome do arquivo, sem pastas. O arquivo fica numa tabela separada (`documentos_arquivos`), no schema de quem enviou.
- Download sempre como anexo (`Content-Disposition: attachment` e `X-Content-Type-Options: nosniff`), pelo backend de quem guarda o arquivo, depois de conferir o acesso ao pet no Cadastro Animal com a identidade de quem pede.
- Documento da clínica: só é enviado se a clínica tiver acesso ao pet. O tutor vigente e todas as clínicas autorizadas veem os documentos de todas as clínicas, como no histórico clínico. Só a clínica autora remove.
- Documento do tutor: nasce **não compartilhado**, a não ser que o tutor marque a opção. A clínica autorizada só vê e baixa os compartilhados. Só quem enviou muda o compartilhamento ou remove.
- Remover não apaga: o documento e o arquivo ficam guardados e somem das listas e dos downloads.

### Vínculo e autorização

- Só o tutor vigente autoriza, revoga e responde pedidos. A clínica que cadastrou o pet (ADR-003) pode ser revogada como qualquer outra.
- Autorização vigente: não revogada e dentro do prazo. O Cadastro Animal confere isso em toda consulta, então o acesso cai sozinho no vencimento. Prazos: sem prazo, 7, 30 ou 90 dias.
- Autorizar de novo uma clínica encerra a autorização anterior (como "renovada", ou "vencida" na data do vencimento) e cria outra. Uma autorização não encerrada por clínica e pet, garantido pelo banco.
- Pedido de acesso: só clínica ativa pede, pelo ID do pet (o mesmo que a busca por microchip mostra). Um pedido pendente por clínica e pet (garantido pelo banco); pedir de novo devolve o mesmo. Clínica que já tem acesso não pede.
- O tutor aprova (escolhendo o prazo) ou recusa; a clínica cancela o próprio pedido enquanto estiver pendente. Autorizar uma clínica que tem pedido pendente também aprova o pedido.
- Nada é apagado: revogar preenche a data e quem revogou; o pedido guarda a situação, a data da resposta e quem respondeu. Cada concessão, revogação, vencimento e pedido fica com data, para a engenharia de dados.
- Clínica inativa não pede nem recebe autorização. Sem notificações no MVP: o tutor vê os pedidos na lista de pets e na página do pet.
- Ao perder o acesso, a clínica não abre mais o prontuário nem baixa documentos do pet; os registros que ela fez continuam no histórico consolidado.

## Onde mexer

| O quê | Arquivo |
| --- | --- |
| Tutor · "Agindo como" (início) | `tutor-web/Views/Home/Index.cshtml` |
| Tutor · meus pets | `tutor-web/Areas/Pets/Views/Pets/Index.cshtml` |
| Tutor · formulário de cadastro do pet (combo de clínica) | `tutor-web/Areas/Pets/Views/Pets/Novo.cshtml` |
| Tutor · detalhe do pet (ID e histórico clínico) | `tutor-web/Areas/Pets/Views/Pets/Detalhe.cshtml` |
| Tutor · página Saúde (vacinas, vermífugos, medicamentos) | `tutor-web/Areas/Saude/Views/Saude/Index.cshtml` e `_TabelaSaude.cshtml` |
| Tutor · formulário de registro de saúde | `tutor-web/Areas/Saude/Views/Saude/Novo.cshtml` |
| Tutor · regras de saúde (validação, origens, compartilhamento) | `tutor-web/Areas/Saude/Services/SaudeService.cs` |
| Tutor · tabela `registros_saude` | `tutor-web/Areas/Saude/Models/RegistroSaude.cs` e `tutor-web/Data/TutorDbContext.cs` |
| Tutor · página Exames e documentos | `tutor-web/Areas/Documentos/Views/Documentos/Index.cshtml` |
| Tutor · formulário de envio de documento | `tutor-web/Areas/Documentos/Views/Documentos/Novo.cshtml` |
| Tutor · regras de documentos (arquivo, compartilhamento, downloads) | `tutor-web/Areas/Documentos/Services/DocumentosService.cs` |
| Tutor · tabelas `documentos` e `documentos_arquivos` | `tutor-web/Areas/Documentos/Models/DocumentoTutor.cs` e `tutor-web/Data/TutorDbContext.cs` |
| Tutor · clínicas com acesso e pedidos (tela) | `tutor-web/Areas/Acesso/Views/Acesso/Index.cshtml` |
| Tutor · montagem da tela de acesso e aviso de pedidos | `tutor-web/Areas/Acesso/Services/AcessoService.cs` |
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
| Clínica · catálogo (tela, regras e API) | `clinica-web/app/modulos/catalogo/` |
| Clínica · vacinas aplicadas (campos, tabela e regras) | `clinica-web/app/modulos/vacinacao/views/_macros.html` e `services.py` |
| Clínica · documentos (envio, download, regras e API) | `clinica-web/app/modulos/documentos/` |
| Clínica · seção de documentos no prontuário | `clinica-web/app/modulos/prontuario/views/pet.html` |
| Clínica · leitura dos registros e documentos do tutor | `clinica-web/app/integracoes/tutor_web/client.py` |
| Clínica · itens da receita (campos e tabela) | `clinica-web/app/modulos/receituario/views/_macros.html` |
| Clínica · regras da receita | `clinica-web/app/modulos/receituario/services.py` |
| Clínica · contrato JSON do histórico para o Tutor | `clinica-web/app/modulos/prontuario/contratos.py` |
| Clínica · pedidos de acesso (tela, botão Pedir acesso e regras) | `clinica-web/app/modulos/acesso/` |
| Clínica · layout, menu e estilos | `clinica-web/app/core/views/base.html` |
| Cadastro Animal · regras de tutor (CPF, reutilização) | `cadastro-animal/Modulos/Tutores/Services/TutorService.cs` |
| Cadastro Animal · regras de pet (tutor x clínica, acesso automático) | `cadastro-animal/Modulos/Pets/Services/PetService.cs` |
| Cadastro Animal · autorizações, prazos e pedidos de acesso | `cadastro-animal/Modulos/Acesso/Services/AcessoService.cs` e `Controllers/AcessoController.cs` |
| Cadastro Animal · tabelas `autorizacoes_acesso` e `pedidos_acesso` | `cadastro-animal/Modulos/Acesso/Models/` e `cadastro-animal/Data/CadastroAnimalDbContext.cs` |
| Endereços entre as aplicações | `appsettings.json` de cada projeto C# e `clinica-web/app/core/config.py` |
