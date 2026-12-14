namespace TutorWeb.Areas.Documentos.Models;

// Exame, laudo, atestado ou outro documento enviado pelo tutor (ADR-006, decisão 1).
// Os documentos enviados pelas clínicas ficam na Clínica Web.
public class DocumentoTutor
{
    public static readonly Dictionary<string, string> Tipos = new()
    {
        ["exame"] = "Exame",
        ["laudo"] = "Laudo",
        ["atestado"] = "Atestado",
        ["outro"] = "Outro",
    };

    public Guid Id { get; set; }
    public Guid PetId { get; set; }          // pertence ao Cadastro Animal: sem chave estrangeira
    public Guid TutorId { get; set; }        // quem enviou
    public string Tipo { get; set; } = "";
    public DateOnly Data { get; set; }
    public string Descricao { get; set; } = "";
    public string NomeArquivo { get; set; } = "";
    public string ContentType { get; set; } = "";   // conferido pelo conteúdo, não pela extensão
    public int Tamanho { get; set; }

    // ADR-006, decisão 4: a clínica autorizada só vê o que o tutor marcar.
    public bool Compartilhado { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
    // Remover não apaga: o documento e o arquivo ficam guardados e somem das listas.
    public DateTimeOffset? RemovidoEm { get; set; }

    public string TipoRotulo => Tipos.GetValueOrDefault(Tipo, Tipo);
}

// O arquivo fica no PostgreSQL (ADR-006, decisão 3), numa tabela separada: as listas não o carregam.
public class DocumentoArquivo
{
    public Guid DocumentoId { get; set; }
    public byte[] Conteudo { get; set; } = [];
}
