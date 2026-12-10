using System.Text.RegularExpressions;
using CadastroAnimal.Core;
using CadastroAnimal.Data;
using CadastroAnimal.Modulos.Tutores.Contratos;
using CadastroAnimal.Modulos.Tutores.Models;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Modulos.Tutores.Services;

public class DadosTutorInvalidosException(Dictionary<string, string> erros) : Exception("Dados do tutor inválidos.")
{
    public Dictionary<string, string> Erros { get; } = erros;
}

// Service público do módulo Tutores.
public partial class TutorService(CadastroAnimalDbContext db, TimeProvider relogio)
{
    // Cadastra o tutor ou, se o CPF já existir, devolve o existente (ADR-003).
    // Repetir a chamada com o mesmo CPF é seguro: não cria duplicado.
    public async Task<TutorCadastroResponse> CadastrarOuReutilizarAsync(CriarTutorRequest req, Ator quem)
    {
        var cpf = Cpf.Normalizar(req.Cpf);
        var existente = await db.Tutores.AsNoTracking().SingleOrDefaultAsync(t => t.Cpf == cpf);
        if (existente is not null) return new(existente.Id, existente.Nome, Criado: false);

        var telefone = Cpf.Normalizar(req.Telefone);   // mesma limpeza: só dígitos
        var email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim().ToLowerInvariant();

        var erros = new Dictionary<string, string>();
        if (!Cpf.Valido(cpf)) erros["cpf"] = "CPF inválido.";
        if (telefone == "" && email is null) erros["telefone"] = "Informe telefone ou e-mail.";
        if (telefone != "" && telefone.Length is < 10 or > 11) erros["telefone"] = "Telefone com DDD: 10 ou 11 dígitos.";
        if (email is not null && !EmailRegex().IsMatch(email)) erros["email"] = "E-mail inválido.";
        if (erros.Count > 0) throw new DadosTutorInvalidosException(erros);

        var tutor = new Tutor
        {
            Id = Guid.CreateVersion7(),
            Nome = req.Nome.Trim(),
            Cpf = cpf,
            Telefone = telefone == "" ? null : telefone,
            Email = email,
            CriadoEm = relogio.GetUtcNow(),
            OrigemTipo = quem.Tipo,
            OrigemId = quem.Id,
        };
        db.Tutores.Add(tutor);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Dois cadastros simultâneos com o mesmo CPF: o índice único barrou o segundo.
            db.ChangeTracker.Clear();
            var outro = await db.Tutores.AsNoTracking().SingleAsync(t => t.Cpf == cpf);
            return new(outro.Id, outro.Nome, Criado: false);
        }
        return new(tutor.Id, tutor.Nome, Criado: true);
    }

    public async Task<TutorResumo?> BuscarPorCpfAsync(string cpf)
    {
        var limpo = Cpf.Normalizar(cpf);
        return await db.Tutores.Where(t => t.Cpf == limpo)
            .Select(t => new TutorResumo(t.Id, t.Nome)).SingleOrDefaultAsync();
    }

    public Task<TutorResumo?> ObterAsync(Guid id) =>
        db.Tutores.Where(t => t.Id == id).Select(t => new TutorResumo(t.Id, t.Nome)).SingleOrDefaultAsync();

    public Task<List<TutorResumo>> ListarAsync() =>
        db.Tutores.OrderBy(t => t.Nome).Select(t => new TutorResumo(t.Id, t.Nome)).ToListAsync();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();
}
