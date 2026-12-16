using Microsoft.EntityFrameworkCore;
using Npgsql;
using TutorWeb.Areas.Acesso.Services;
using TutorWeb.Areas.Documentos.Services;
using TutorWeb.Areas.Pets.Services;
using TutorWeb.Areas.Saude.Services;
using TutorWeb.Core;
using TutorWeb.Data;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Banco do Tutor (schema "tutor", ADR-005: primeiras tabelas). O texto vem de appsettings;
// a senha vem de fora do repositório (user-secrets ou variável de ambiente Postgres__Password).
var conexao = new NpgsqlConnectionStringBuilder(builder.Configuration.GetConnectionString("Tutor"))
{
    Password = builder.Configuration["Postgres:Password"],
}.ConnectionString;
builder.Services.AddDbContext<TutorDbContext>(o => o.UseNpgsql(conexao,
    npg => npg.MigrationsHistoryTable("__ef_migrations", TutorDbContext.Schema)));
builder.Services.AddSingleton(TimeProvider.System);
// Tutor escolhido em "Agindo como" (identidade de teste, ADR-003).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<TutorAtual>();

// Cliente do Cadastro Animal com timeout curto: se o serviço cair, a tela mostra erro tratável.
builder.Services.AddHttpClient<CadastroAnimalClient>(http =>
{
    http.BaseAddress = new Uri(builder.Configuration["CadastroAnimal:BaseUrl"]!);
    http.Timeout = TimeSpan.FromSeconds(5);
});

// Cliente da Clínica Web, dona do cadastro de clínicas (ADR-002).
builder.Services.AddHttpClient<ClinicaWebClient>(http =>
{
    http.BaseAddress = new Uri(builder.Configuration["ClinicaWeb:BaseUrl"]!);
    http.Timeout = TimeSpan.FromSeconds(5);
});

// Services das Areas (ADR-001).
builder.Services.AddScoped<PetsService>();
builder.Services.AddScoped<SaudeService>();
builder.Services.AddScoped<DocumentosService>();
builder.Services.AddScoped<AcessoService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
else
{
    // Em desenvolvimento, aplica as migrações pendentes ao subir (como o Cadastro Animal).
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<TutorDbContext>().Database.Migrate();
}
app.UseRouting();

app.MapStaticAssets();

// Area Pets: /pets (meus pets), /pets/novo, /pets/detalhe/{id}
app.MapAreaControllerRoute(
    name: "pets",
    areaName: "Pets",
    pattern: "pets/{action=Index}/{id?}",
    defaults: new { controller = "Pets" });

// Area Saude: /saude/{petId}, /saude/{petId}/novo?tipo=vacina, /saude/{petId}/remover/{id}
app.MapAreaControllerRoute(
    name: "saude",
    areaName: "Saude",
    pattern: "saude/{petId:guid}/{action=Index}/{id?}",
    defaults: new { controller = "Saude" });

// Area Documentos (ADR-006): /documentos/{petId}, /documentos/{petId}/novo, /documentos/{petId}/arquivo/{id}...
app.MapAreaControllerRoute(
    name: "documentos",
    areaName: "Documentos",
    pattern: "documentos/{petId:guid}/{action=Index}/{id?}",
    defaults: new { controller = "Documentos" });

// Area Acesso (ADR-007): /acesso/{petId}, e os POSTs /acesso/{petId}/autorizar, /revogar/{id}, /aprovar/{id}, /recusar/{id}
app.MapAreaControllerRoute(
    name: "acesso",
    areaName: "Acesso",
    pattern: "acesso/{petId:guid}/{action=Index}/{id?}",
    defaults: new { controller = "Acesso" });

// APIs para a Clínica Web (rotas nos próprios controllers):
// GET /api/pets/{petId}/registros-saude, GET /api/pets/{petId}/documentos[/{id}/arquivo].
app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
