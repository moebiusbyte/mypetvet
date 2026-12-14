# MyPetVet — instruções para o Copilot

Responda e revise sempre em **português do Brasil**.

## O projeto

Plataforma veterinária com três aplicações, cada uma dona do seu schema no PostgreSQL:

- `cadastro-animal/` (C# API, schema `cadastro_animal`): pets, tutores, tutela e autorizações de acesso.
- `tutor-web/` (C# MVC com Areas, schema `tutor`): app do tutor; registros de saúde do tutor.
- `clinica-web/` (FastAPI + Jinja2 + SQLAlchemy/Alembic, schema `clinica`): clínicas, veterinários, catálogo, prontuário, receituário, vacinas aplicadas.

O `README.md` descreve as regras de negócio e os contratos entre as aplicações.

## Arquitetura (ADRs)

- Módulo por domínio por fora; controller fino, regra no service. Uma aplicação nunca acessa o schema de outra: usa a API dela pelos clients de integração.
- Toda leitura ou escrita de dados de um pet confere o acesso no Cadastro Animal (tutor vigente ou clínica autorizada).
- Atendimento assinado por veterinário ativo da própria clínica; só a clínica que registrou edita; cada edição guarda a versão anterior e edição concorrente é recusada.
- Catálogo único (Clínica Web) obrigatório nos formulários: só item ativo do tipo certo; o registro guarda o nome do item no momento.
- Nada de histórico apagado: tutela, versões e registros removidos ficam guardados.
- Chamadas entre aplicações: timeout de 5 s e tela degradada com aviso quando a outra aplicação está fora.

## Ao revisar um pull request

Foque, nesta ordem:

1. Bugs e regras de negócio quebradas.
2. Segurança: acesso ao pet não conferido, dado de outra clínica exposto, SQL com concatenação de texto, segredo no código ou em `appsettings.json`.
3. Contrato entre aplicações alterado de um lado só.
4. Model alterado sem migração (EF Core ou Alembic) ou migração que perde dados.
5. Regra de negócio colocada em controller ou view.

Não comente estilo, formatação, nomes em português ou preferências pessoais. A falta de autenticação (identidade de teste via "Agindo como" e cabeçalhos `X-Ator-*`) é conhecida: não aponte como bug. Cada comentário deve dizer o problema, o cenário que quebra e a sugestão de correção.
