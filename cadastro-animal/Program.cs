using CadastroAnimal.Data;
using CadastroAnimal.Integracoes.ClinicaWeb;
using CadastroAnimal.Modulos.Acesso.Services;
using CadastroAnimal.Modulos.Pets.Services;
using CadastroAnimal.Modulos.Tutela.Services;
using CadastroAnimal.Modulos.Tutores.Services;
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

// Cliente da Clínica Web para validar clínicas nas autorizações (ADR-002).
builder.Services.AddHttpClient<ClinicaWebClient>(http =>
{
    http.BaseAddress = new Uri(builder.Configuration["ClinicaWeb:BaseUrl"]!);
    http.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddSingleton(TimeProvider.System);
// Services de cada módulo (ADR-001: regras de negócio fora dos controllers).
builder.Services.AddScoped<PetService>();
builder.Services.AddScoped<TutelaService>();
builder.Services.AddScoped<AcessoService>();
builder.Services.AddScoped<TutorService>();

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

    // SOMENTE DESENVOLVIMENTO: lista tutores para o seletor "Agindo como" do Tutor Web
    // (identidade de teste). Não existe em produção, onde o tutor virá do login.
    app.MapGet("/demo/tutores", (TutorService tutores) => tutores.ListarAsync());
}

app.MapControllers();
app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));

app.Run();
