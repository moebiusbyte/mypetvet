using System.Net.Http.Json;

namespace TutorWeb.Integracoes.ClinicaWeb;

// Contrato de GET /api/clinicas na Clínica Web (ADR-002).
public record ClinicaResumo(Guid Id, string NomeFantasia, string Cidade, string Uf, string Situacao)
{
    public string Rotulo => $"{NomeFantasia} · {Cidade}/{Uf}";
}

public class ClinicaWebIndisponivelException() :
    Exception("A lista de clínicas está indisponível no momento.");

// Cliente HTTP da Clínica Web. Timeout configurado no Program.cs.
public class ClinicaWebClient(HttpClient http)
{
    public async Task<List<ClinicaResumo>> ListarAtivasAsync()
    {
        try
        {
            return await http.GetFromJsonAsync<List<ClinicaResumo>>("api/clinicas?situacao=ativa") ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException();
        }
    }
}
