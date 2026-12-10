namespace TutorWeb.Core;

// SOMENTE IDENTIDADE DE TESTE (ADR-003): o tutor escolhido em "Agindo como" fica num
// cookie. Qualquer um pode trocar esse valor; substituir pelo login antes de dados reais.
public class TutorAtual(IHttpContextAccessor contexto)
{
    public const string Cookie = "mypetvet_tutor";

    public Guid? Id =>
        Guid.TryParse(contexto.HttpContext?.Request.Cookies[Cookie], out var id) ? id : null;

    public void Definir(Guid id) =>
        contexto.HttpContext!.Response.Cookies.Append(Cookie, id.ToString(),
            new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true });
}
