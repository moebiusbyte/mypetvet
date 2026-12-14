---
applyTo: "cadastro-animal/**,tutor-web/**"
---

# Cadastro Animal e Tutor Web (C# · ASP.NET Core · EF Core, .NET 10)

- Nullable está ligado: aponte `!` usado para calar o compilador quando o valor pode mesmo ser nulo.
- Controllers finos; regra de negócio no service da Area ou do módulo.
- POST de formulário MVC precisa de `[ValidateAntiForgeryToken]`.
- Use `async`/`await` de ponta a ponta; nada de `.Result` ou `.Wait()`.
- Mudou uma entidade ou o `DbContext`? Precisa de migração em `Data/Migrations`.
- Clients em `Integracoes/` são contratos com outras aplicações: mudança de campo precisa do outro lado junto, e a indisponibilidade vira tela de aviso (ex.: `Indisponivel.cshtml`), não erro 500.
- Senha e connection string nunca em `appsettings*.json`; use `dotnet user-secrets`.
