namespace CadastroAnimal.Core;

// SOMENTE PARA DADOS FICTÍCIOS. Quem chama a API diz quem é pelos cabeçalhos
// X-Ator-Tipo (tutor | clinica) e X-Ator-Id. Qualquer um pode forjar esses valores:
// antes de aceitar dados reais, a identidade precisa vir de autenticação de verdade.
public record Ator(string Tipo, string Id)
{
    public const string Tutor = "tutor";
    public const string Clinica = "clinica";

    public bool EhTutor => Tipo == Tutor;
    public bool EhClinica => Tipo == Clinica;

    public static Ator? DaRequisicao(HttpRequest req)
    {
        var tipo = req.Headers["X-Ator-Tipo"].ToString().Trim().ToLowerInvariant();
        var id = req.Headers["X-Ator-Id"].ToString().Trim();
        if (id.Length == 0 || (tipo != Tutor && tipo != Clinica)) return null;
        return new Ator(tipo, id);
    }
}
