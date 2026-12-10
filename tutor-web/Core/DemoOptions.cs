namespace TutorWeb.Core;

// Dados fictícios da primeira entrega (seção "Demo" do appsettings.json).
// Substituir pelo usuário autenticado antes de aceitar dados reais.
public class DemoOptions
{
    public string TutorId { get; set; } = "tutor-demo";
    public List<ClinicaDemo> Clinicas { get; set; } = [];
}

public class ClinicaDemo
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
}
