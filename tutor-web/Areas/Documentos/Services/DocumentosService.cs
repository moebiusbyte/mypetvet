using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using TutorWeb.Areas.Documentos.Models;
using TutorWeb.Data;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Documentos.Services;

// Regras da Area Documentos (ADR-006):
// - só o tutor vigente vê e envia documentos do pet (conferido no Cadastro Animal);
// - a clínica autorizada vê só os documentos marcados como compartilhados;
// - só quem enviou muda o compartilhamento ou remove; remover não apaga.
public class DocumentosService(TutorDbContext db, CadastroAnimalClient cadastro, ClinicaWebClient clinica, TimeProvider relogio)
{
    public const int TamanhoMaximo = 10 * 1024 * 1024;   // 10 MB

    // Assinatura dos primeiros bytes de cada formato aceito.
    private static readonly (byte[] Assinatura, string ContentType)[] Formatos =
    [
        ("%PDF-"u8.ToArray(), "application/pdf"),
        ([0xFF, 0xD8, 0xFF], "image/jpeg"),
        ([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], "image/png"),
    ];

    private DateOnly Hoje => DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);

    private IQueryable<DocumentoTutor> DocumentosDoPet(Guid petId) =>
        db.Documentos.Where(d => d.PetId == petId && d.RemovidoEm == null);

    public static string? TipoDoConteudo(ReadOnlySpan<byte> conteudo)
    {
        foreach (var (assinatura, contentType) in Formatos)
            if (conteudo.StartsWith(assinatura)) return contentType;
        return null;
    }

    // Lista do pet, com as duas origens. Null se o tutor não for o tutor vigente (ou o pet não existir).
    public async Task<DocumentosPetViewModel?> CarregarAsync(Guid petId, Guid tutorId)
    {
        var pet = await cadastro.ConsultarPetAsync(petId, tutorId);
        if (pet is null) return null;

        var meus = await DocumentosDoPet(petId).OrderByDescending(d => d.Data).ThenByDescending(d => d.CriadoEm)
            .ToListAsync();
        var dasClinicas = new List<LinhaDocumento>();
        string? aviso = null;
        try
        {
            dasClinicas = (await clinica.DocumentosAsync(petId, tutorId))
                .Select(d => new LinhaDocumento(d.Id, d.Data, d.Tipo, d.Descricao, d.NomeArquivo, d.Tamanho,
                    true, d.ClinicaNome, true, false))
                .ToList();
        }
        catch (ClinicaWebIndisponivelException e)
        {
            aviso = e.Message;
        }

        return new DocumentosPetViewModel
        {
            PetId = petId,
            PetNome = pet.Nome,
            DoTutor = meus.Select(d => new LinhaDocumento(d.Id, d.Data, d.Tipo, d.Descricao, d.NomeArquivo, d.Tamanho,
                false, d.TutorId == tutorId ? "Você" : "Outro tutor", d.Compartilhado, d.TutorId == tutorId)).ToList(),
            DasClinicas = dasClinicas,
            AvisoClinica = aviso,
        };
    }

    // Nome do pet para o formulário. Null se o tutor não puder ver o pet.
    public async Task<string?> NomeDoPetAsync(Guid petId, Guid tutorId) =>
        (await cadastro.ConsultarPetAsync(petId, tutorId))?.Nome;

    // Valida e grava documento + arquivo. Os erros vão para o ModelState, por campo.
    public async Task<bool> EnviarAsync(Guid petId, Guid tutorId, NovoDocumentoViewModel f, ModelStateDictionary erros)
    {
        if (f.Tipo is not null && !DocumentoTutor.Tipos.ContainsKey(f.Tipo))
            erros.AddModelError(nameof(f.Tipo), "Escolha o tipo do documento.");
        if (f.Data is null) erros.AddModelError(nameof(f.Data), "Informe a data do documento.");
        else if (f.Data > Hoje) erros.AddModelError(nameof(f.Data), "Data no futuro.");
        if (string.IsNullOrWhiteSpace(f.Descricao))
            erros.AddModelError(nameof(f.Descricao), "Descreva o documento (ex.: hemograma completo).");

        byte[]? conteudo = null;
        string? contentType = null;
        if (f.Arquivo is null || f.Arquivo.Length == 0)
            erros.AddModelError(nameof(f.Arquivo), "Escolha o arquivo.");
        else if (f.Arquivo.Length > TamanhoMaximo)
            erros.AddModelError(nameof(f.Arquivo), "Arquivo com até 10 MB.");
        else
        {
            using var ms = new MemoryStream();
            await f.Arquivo.CopyToAsync(ms);
            conteudo = ms.ToArray();
            contentType = TipoDoConteudo(conteudo);
            if (contentType is null) erros.AddModelError(nameof(f.Arquivo), "Envie um PDF, JPEG ou PNG.");
        }
        if (!erros.IsValid) return false;

        var nome = Path.GetFileName(f.Arquivo!.FileName.Replace('\\', '/')).Trim();
        if (nome.Length == 0) nome = "arquivo";
        if (nome.Length > 200) nome = nome[^200..];

        var doc = new DocumentoTutor
        {
            Id = Guid.CreateVersion7(),
            PetId = petId,
            TutorId = tutorId,
            Tipo = f.Tipo!,
            Data = f.Data!.Value,
            Descricao = f.Descricao!.Trim(),
            NomeArquivo = nome,
            ContentType = contentType!,
            Tamanho = conteudo!.Length,
            Compartilhado = f.Compartilhado,
            CriadoEm = relogio.GetUtcNow(),
        };
        db.Documentos.Add(doc);
        db.DocumentosArquivos.Add(new DocumentoArquivo { DocumentoId = doc.Id, Conteudo = conteudo });
        await db.SaveChangesAsync();   // documento e arquivo juntos
        return true;
    }

    public async Task<bool> AlterarCompartilhamentoAsync(Guid petId, Guid tutorId, Guid documentoId, bool compartilhado)
    {
        var d = await DocumentosDoPet(petId).SingleOrDefaultAsync(d => d.Id == documentoId && d.TutorId == tutorId);
        if (d is null) return false;
        d.Compartilhado = compartilhado;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RemoverAsync(Guid petId, Guid tutorId, Guid documentoId)
    {
        var d = await DocumentosDoPet(petId).SingleOrDefaultAsync(d => d.Id == documentoId && d.TutorId == tutorId);
        if (d is null) return false;
        d.RemovidoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync();
        return true;
    }

    // Download de um documento do tutor pelo tutor vigente. Null se não puder.
    public async Task<ArquivoBaixado?> ArquivoParaTutorAsync(Guid petId, Guid tutorId, Guid documentoId)
    {
        if (await cadastro.ConsultarPetAsync(petId, tutorId) is null) return null;
        return await ArquivoAsync(DocumentosDoPet(petId).Where(d => d.Id == documentoId));
    }

    // Download de um documento de clínica, pela Clínica Web (que confere o acesso do tutor).
    public Task<ArquivoBaixado?> ArquivoDaClinicaAsync(Guid petId, Guid tutorId, Guid documentoId) =>
        clinica.BaixarDocumentoAsync(petId, documentoId, tutorId);

    // ---------- para a Clínica Web (só os compartilhados) ----------

    // Null se a clínica não tiver acesso ao pet.
    public async Task<List<DocumentoCompartilhado>?> CompartilhadosParaClinicaAsync(Guid petId, string clinicaId)
    {
        if (!await cadastro.ClinicaPodeConsultarAsync(petId, clinicaId)) return null;
        return await DocumentosDoPet(petId).Where(d => d.Compartilhado)
            .OrderByDescending(d => d.Data).ThenByDescending(d => d.CriadoEm)
            .Select(d => new DocumentoCompartilhado(d.Id, d.Tipo, d.Data, d.Descricao, d.NomeArquivo, d.ContentType,
                d.Tamanho, d.CriadoEm))
            .ToListAsync();
    }

    public async Task<ArquivoBaixado?> ArquivoParaClinicaAsync(Guid petId, string clinicaId, Guid documentoId)
    {
        if (!await cadastro.ClinicaPodeConsultarAsync(petId, clinicaId)) return null;
        return await ArquivoAsync(DocumentosDoPet(petId).Where(d => d.Id == documentoId && d.Compartilhado));
    }

    private async Task<ArquivoBaixado?> ArquivoAsync(IQueryable<DocumentoTutor> consulta)
    {
        var achado = await consulta
            .Join(db.DocumentosArquivos, d => d.Id, a => a.DocumentoId, (d, a) => new { d.ContentType, d.NomeArquivo, a.Conteudo })
            .SingleOrDefaultAsync();
        return achado is null ? null : new ArquivoBaixado(achado.ContentType, achado.NomeArquivo, achado.Conteudo);
    }
}
