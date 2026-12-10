using CadastroAnimal.Data;
using CadastroAnimal.Modulos.Acesso.Services;
using CadastroAnimal.Modulos.Pets.Services;
using CadastroAnimal.Modulos.Tutela.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Conexão: o texto vem de appsettings; a senha vem de fora do repositório
// (user-secrets em desenvolvimento ou variável de ambiente Postgres__Password).
var conexao = new NpgsqlConnectionStringBuilder(builder.Configuration.GetConnectionString("CadastroAnimal"))
{
    Password = builder.Configuration["Postgres:Password"],
}.ConnectionString;

builder.Services.AddDbContext<CadastroAnimalDbContext>(o => o.UseNpgsql(conexao,
    npg => npg.MigrationsHistoryTable("__ef_migrations", CadastroAnimalDbContext.Schema)));

builder.Services.AddSingleton(TimeProvider.System);
// Services de cada módulo (ADR-001: regras de negócio fora dos controllers).
builder.Services.AddScoped<PetService>();
builder.Services.AddScoped<TutelaService>();
builder.Services.AddScoped<AcessoService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // Em desenvolvimento, aplica as migrações pendentes ao subir.
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<CadastroAnimalDbContext>().Database.Migrate();
}

app.MapControllers();
app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));

app.Run();
