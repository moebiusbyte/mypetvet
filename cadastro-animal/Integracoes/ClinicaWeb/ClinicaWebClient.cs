using System.Net;
using System.Net.Http.Json;

namespace CadastroAnimal.Integracoes.ClinicaWeb;

// Contrato de GET /api/clinicas/{id} na Clínica Web, dona do cadastro de clínicas (ADR-002).
public record ClinicaResumo(Guid Id, string NomeFantasia, string Cidade, string Uf, string Situacao);

public class ClinicaWebIndisponivelException()
    : Exception("Não foi possível validar a clínica: a Clínica Web está indisponível.");

public class ClinicaWebClient(HttpClient http)
{
    // Devolve null quando a clínica não existe.
    public async Task<ClinicaResumo?> ObterAsync(string clinicaId)
    {
        try
        {
            var resp = await http.GetAsync($"api/clinicas/{Uri.EscapeDataString(clinicaId)}");
            if (resp.StatusCode == HttpStatusCode.NotFound) return null;
            if (!resp.IsSuccessStatusCode) throw new ClinicaWebIndisponivelException();
            return await resp.Content.ReadFromJsonAsync<ClinicaResumo>();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException();
        }
    }
}
