---
applyTo: "clinica-web/**"
---

# Clínica Web (Python · FastAPI · SQLAlchemy 2 · Alembic)

- Rotas em `controllers.py` só leem o formulário, chamam o service e montam a resposta. Validação e regra ficam em `services.py`, que levanta `DadosInvalidos` com um dicionário de erros por campo.
- Use `Session` via `Depends(sessao)`. Commit acontece no service; em `IntegrityError`, faça `rollback()` antes de seguir.
- Consultas com `select()` do SQLAlchemy 2, nunca SQL montado com texto.
- Mudou um model? Precisa de revisão Alembic em `migrations/versions/`.
- Rotas `/api/...` são contratos com o Tutor Web ou o Cadastro Animal: mudança de campo precisa do lado C# junto.
- Chamadas para outras aplicações só pelos clients em `app/integracoes/`, com timeout e tratamento de indisponibilidade.
- Templates Jinja2: não use `|safe` em dado digitado pelo usuário.
