using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Models;

namespace TutorWeb.Controllers;

public class HomeController(CadastroAnimalClient cadastro, TutorAtual tutorAtual) : Controller
{
    // Início: escolher "como qual tutor" agir (identidade de teste, ADR-003).
    public async Task<IActionResult> Index()
    {
        try
        {
            ViewData["Tutores"] = await cadastro.ListarTutoresDemoAsync();
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Tutores"] = new List<TutorResumo>();
            ViewData["Erro"] = e.Message;
        }
        ViewData["TutorAtual"] = tutorAtual.Id;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AgirComo(Guid tutorId)
    {
        tutorAtual.Definir(tutorId);
        return RedirectToAction("Index", "Pets", new { area = "Pets" });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
