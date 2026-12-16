# MyPetVet — contexto para o Claude

Plataforma veterinária com três aplicações independentes, cada uma com o seu schema no mesmo PostgreSQL. O `README.md` é a fonte de verdade para regras de negócio, contratos entre as aplicações e "onde mexer": leia antes de mudar ou revisar código.

## Aplicações

| Pasta | Tecnologia | Schema | Porta |
| --- | --- | --- | --- |
| `cadastro-animal/` | C# · ASP.NET Core API · EF Core (.NET 10, nullable ligado) | `cadastro_animal` | 5100 |
| `tutor-web/` | C# · ASP.NET Core MVC com Areas · EF Core | `tutor` | 5200 |
| `clinica-web/` | Python 3.13 · FastAPI + Jinja2 · SQLAlchemy 2 + Alembic | `clinica` | 5300 |

## Decisões de arquitetura (ADRs, registradas no Notion)

- **ADR-001:** módulo por domínio por fora (`Modulos/`, `Areas/`, `app/modulos/`), MVC + services por dentro. Regra de negócio fica no service, não no controller nem na view. Cada aplicação só toca o próprio schema; dado de outra aplicação vem pela API dela (`Integracoes/` ou `app/integracoes/`).
- **ADR-002:** clínicas são cadastradas na Clínica Web; Tutor e Cadastro Animal leem pela API.
- **ADR-003:** a clínica pode cadastrar pet e tutor; ganha acesso automático ao pet; confere o microchip antes.
- **ADR-004:** prontuário e receituário na Clínica Web. Atendimento assinado por veterinário ativo da clínica; receita nasce dentro do atendimento; edição guarda a versão anterior e recusa edição concorrente.
- **ADR-005:** vacinas e medicamentos nos dois produtos. Catálogo único da plataforma na Clínica Web, obrigatório em todos os formulários (só itens ativos do tipo certo); cada registro guarda o nome do item como era no momento. Sem lembretes no MVP.
- **ADR-006:** exames e documentos nos dois produtos, cada um com os seus. Arquivo PDF/JPEG/PNG até 10 MB, tipo conferido pelos bytes, guardado em `bytea` numa tabela separada. Download só pelo backend de quem guarda, como anexo e com `nosniff`. A clínica só vê documentos do tutor marcados como compartilhados.
- **ADR-007:** a clínica pede acesso e o tutor vigente aprova ou recusa; o tutor também autoriza e revoga direto. Autorização com prazo opcional (7, 30 ou 90 dias), conferido em toda consulta. Autorizações e pedidos ficam no Cadastro Animal e nunca são apagados (revogar, recusar e cancelar só preenchem datas). Troca de tutor fora do MVP.

## Regras que não podem quebrar

- **Acesso ao pet:** toda leitura ou escrita de dados de um pet confere o acesso no Cadastro Animal (tutor vigente ou clínica autorizada). Clínica sem acesso recebe "acesso negado".
- **Histórico nunca se apaga:** tutela, versões de atendimento/receita e registros removidos pelo tutor ficam guardados (remoção lógica).
- **Falha de integração:** chamadas entre aplicações têm timeout de 5 s e a tela degrada com aviso, sem quebrar (ver o README).
- **Identidade de teste:** não há autenticação ainda ("Agindo como", cabeçalhos `X-Ator-Tipo`/`X-Ator-Id`). Não trate isso como bug, mas aponte código novo que dependa disso de um jeito difícil de trocar depois.
- **Segredos:** senha do banco em `.env` (Python) ou `dotnet user-secrets` (C#), nunca no repositório.

## Convenções

- Código, nomes, mensagens de commit, telas e mensagens de erro em **português**.
- Mudou um model? Precisa de migração: EF Core em `Data/Migrations` ou Alembic em `clinica-web/migrations/versions`.
- Mudou um contrato entre aplicações (`contratos.py`, `*Contratos.cs`, clients em `Integracoes/`)? Os dois lados precisam mudar juntos, e a tabela "Como as aplicações conversam" do README também.
- Mudou uma regra de negócio? Atualize a seção "Regras" do README.
- Commits no formato `feat:`, `fix:`, `chore:`, citando o ADR quando houver.

## Como revisar um PR

Em português, direto, sem elogios genéricos. Priorize, nesta ordem:

1. Bugs e regras de negócio quebradas (as regras acima e as do README).
2. Segurança: acesso ao pet não conferido, dado de outra clínica vazando, SQL montado com texto, segredo no código.
3. Integração: contrato mudado de um lado só, chamada sem timeout ou sem tratamento de indisponibilidade.
4. Banco: model sem migração, migração que perde dados.
5. Fuga da arquitetura do ADR-001.

Não comente estilo, formatação ou preferência pessoal. Se não achar problema real, diga isso em uma linha.
