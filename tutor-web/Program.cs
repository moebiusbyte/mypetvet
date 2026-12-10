using TutorWeb.Areas.Pets.Services;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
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

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseRouting();

app.MapStaticAssets();

// Area Pets: /pets (meus pets), /pets/novo, /pets/detalhe/{id}
app.MapAreaControllerRoute(
    name: "pets",
    areaName: "Pets",
    pattern: "pets/{action=Index}/{id?}",
    defaults: new { controller = "Pets" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
