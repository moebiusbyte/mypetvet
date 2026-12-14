using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using TutorWeb.Areas.Saude.Models;
using TutorWeb.Data;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Saude.Services;

// Regras da Area Saude (ADR-005): registros do tutor + vacinas aplicadas pela clínica.
public class SaudeService(TutorDbContext db, CadastroAnimalClient cadastro, ClinicaWebClient clinica, TimeProvider relogio)
{
    private DateOnly Hoje => DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);

    private IQueryable<RegistroSaude> RegistrosDoPet(Guid petId) =>
        db.RegistrosSaude.Where(r => r.PetId == petId && r.RemovidoEm == null);

    // Carteira de saúde do pet. Null se o tutor não for o tutor vigente (ou o pet não existir).
    public async Task<SaudePetViewModel?> CarregarAsync(Guid petId, Guid tutorId)
    {
        var pet = await cadastro.ConsultarPetAsync(petId, tutorId);
        if (pet is null) return null;

        var registros = await RegistrosDoPet(petId).OrderByDescending(r => r.Data).ToListAsync();
        LinhaSaude Linha(RegistroSaude r, string? detalhe) => new(
            r.Data, r.Nome, r.TutorId == tutorId ? "Você" : "Outro tutor", false, detalhe, r.ProximaDose,
            r.Id, r.TutorId == tutorId);

        // Vacinas aplicadas pela clínica vêm do histórico clínico da Clínica Web.
        var vacinasClinica = new List<LinhaSaude>();
        string? aviso = null;
        try
        {
            foreach (var a in await clinica.HistoricoAsync(petId, tutorId))
                foreach (var v in a.Vacinas)
                    vacinasClinica.Add(new(a.Data, v.Vacina, $"{a.ClinicaNome} · {a.VeterinarioNome}", true,
                        v.Lote is null ? null : $"Lote {v.Lote}", v.ProximaDose, null, false));
        }
        catch (ClinicaWebIndisponivelException e)
        {
            aviso = e.Message + " As vacinas aplicadas pelas clínicas não aparecem agora.";
        }

        static string? Juntar(params string?[] partes) =>
            string.Join(" · ", partes.Where(p => !string.IsNullOrWhiteSpace(p))) is { Length: > 0 } s ? s : null;

        var medicamentos = registros.Where(r => r.Tipo == "medicamento").ToList();
        LinhaSaude LinhaMedicamento(RegistroSaude r) => Linha(r, Juntar(r.Dose, r.Frequencia,
            r.DataFim is null ? "sem data de fim" : $"até {r.DataFim:dd/MM/yyyy}", r.Observacoes));

        return new SaudePetViewModel
        {
            PetId = petId,
            PetNome = pet.Nome,
            Vacinas = registros.Where(r => r.Tipo == "vacina")
                .Select(r => Linha(r, Juntar(r.Local, r.Lote is null ? null : $"Lote {r.Lote}", r.Observacoes)))
                .Concat(vacinasClinica).OrderByDescending(l => l.Data).ToList(),
            Vermifugos = registros.Where(r => r.Tipo == "vermifugo")
                .Select(r => Linha(r, Juntar(r.Dose, r.Observacoes))).ToList(),
            MedicamentosEmUso = medicamentos.Where(r => r.EmUso(Hoje)).Select(LinhaMedicamento).ToList(),
            MedicamentosAnteriores = medicamentos.Where(r => !r.EmUso(Hoje)).Select(LinhaMedicamento).ToList(),
            AvisoClinica = aviso,
        };
    }

    // Monta o formulário. Null se o tutor não puder ver o pet.
    public async Task<bool> PrepararFormularioAsync(Guid petId, Guid tutorId, NovoRegistroViewModel form)
    {
        var pet = await cadastro.ConsultarPetAsync(petId, tutorId);
        if (pet is null) return false;
        form.PetNome = pet.Nome;
        if (!RegistroSaude.Tipos.ContainsKey(form.Tipo)) form.Tipo = "vacina";
        try
        {
            form.Opcoes = await clinica.ListarCatalogoAsync(form.Tipo);
            form.AvisoCatalogo = null;
        }
        catch (ClinicaWebIndisponivelException e)
        {
            form.Opcoes = [];
            form.AvisoCatalogo = e.Message;
        }
        return true;
    }

    // Vindo da receita: descobre o tipo (medicamento ou vermífugo) pelo item do catálogo.
    public async Task AjustarTipoPeloCatalogoAsync(NovoRegistroViewModel form)
    {
        if (form.CatalogoItemId is not { } id) return;
        try
        {
            if (await clinica.ObterItemCatalogoAsync(id) is { } item) form.Tipo = item.Tipo;
        }
        catch (ClinicaWebIndisponivelException)
        {
            // O formulário mostra o aviso do catálogo; o tipo fica como veio.
        }
    }

    // Valida e grava. Os erros vão para o ModelState, por campo.
    public async Task<bool> RegistrarAsync(Guid petId, Guid tutorId, NovoRegistroViewModel f, ModelStateDictionary erros)
    {
        if (f.Data is null) erros.AddModelError(nameof(f.Data), "Informe a data.");
        else if (f.Data > Hoje) erros.AddModelError(nameof(f.Data), "Data no futuro.");
        if (f.ProximaDose is not null && f.Data is not null && f.ProximaDose <= f.Data)
            erros.AddModelError(nameof(f.ProximaDose), "A próxima dose deve ser depois da data.");
        if (f.Tipo == "medicamento")
        {
            if (string.IsNullOrWhiteSpace(f.Dose)) erros.AddModelError(nameof(f.Dose), "Informe a dose.");
            if (string.IsNullOrWhiteSpace(f.Frequencia)) erros.AddModelError(nameof(f.Frequencia), "Informe a frequência.");
            if (f.DataFim is not null && f.Data is not null && f.DataFim < f.Data)
                erros.AddModelError(nameof(f.DataFim), "A data de fim não pode ser antes do início.");
        }

        // O catálogo é obrigatório (ADR-005, decisão 6): item ativo e do tipo escolhido.
        ItemCatalogo? item = null;
        if (f.CatalogoItemId is null)
            erros.AddModelError(nameof(f.CatalogoItemId), $"Escolha {f.TipoRotulo.ToLowerInvariant()} do catálogo.");
        else
        {
            try
            {
                item = await clinica.ObterItemCatalogoAsync(f.CatalogoItemId.Value);
            }
            catch (ClinicaWebIndisponivelException e)
            {
                erros.AddModelError("", e.Message + " Tente novamente em instantes.");
                return false;
            }
            if (item is null || item.Situacao != "ativo" || item.Tipo != f.Tipo)
                erros.AddModelError(nameof(f.CatalogoItemId), $"Escolha {f.TipoRotulo.ToLowerInvariant()} ativo do catálogo.");
        }
        if (!erros.IsValid) return false;

        // Só o que faz sentido para o tipo é gravado.
        var vacina = f.Tipo == "vacina";
        var medicamento = f.Tipo == "medicamento";
        db.RegistrosSaude.Add(new RegistroSaude
        {
            Id = Guid.CreateVersion7(),
            PetId = petId,
            TutorId = tutorId,
            Tipo = f.Tipo,
            CatalogoItemId = item!.Id,
            Nome = item.Nome,
            Data = f.Data!.Value,
            Dose = vacina ? null : Limpo(f.Dose),
            Frequencia = medicamento ? Limpo(f.Frequencia) : null,
            DataFim = medicamento ? f.DataFim : null,
            Local = vacina ? Limpo(f.Local) : null,
            Lote = vacina ? Limpo(f.Lote) : null,
            ProximaDose = medicamento ? null : f.ProximaDose,
            Observacoes = Limpo(f.Observacoes),
            OrigemAtendimentoId = medicamento || f.Tipo == "vermifugo" ? f.OrigemAtendimentoId : null,
            CriadoEm = relogio.GetUtcNow(),
        });
        await db.SaveChangesAsync();
        return true;
    }

    // O tutor remove só o que ele mesmo registrou. O registro fica guardado como removido.
    public async Task<bool> RemoverAsync(Guid petId, Guid tutorId, Guid registroId)
    {
        var r = await RegistrosDoPet(petId).SingleOrDefaultAsync(r => r.Id == registroId && r.TutorId == tutorId);
        if (r is null) return false;
        r.RemovidoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync();
        return true;
    }

    // Para a Clínica Web (compartilhamento nos dois sentidos). Null se a clínica não tiver acesso.
    public async Task<List<RegistroSaudeResumo>?> RegistrosParaClinicaAsync(Guid petId, string clinicaId)
    {
        if (!await cadastro.ClinicaPodeConsultarAsync(petId, clinicaId)) return null;
        return await RegistrosDoPet(petId).OrderByDescending(r => r.Data)
            .Select(r => new RegistroSaudeResumo(r.Id, r.Tipo, r.CatalogoItemId, r.Nome, r.Data, r.Dose, r.Frequencia,
                r.DataFim, r.Local, r.Lote, r.ProximaDose, r.Observacoes, r.CriadoEm))
            .ToListAsync();
    }

    private static string? Limpo(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
