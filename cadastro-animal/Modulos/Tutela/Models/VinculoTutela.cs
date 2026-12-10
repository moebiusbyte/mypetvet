namespace CadastroAnimal.Modulos.Tutela.Models;

// Vínculo temporal entre pet e tutor. Vigente = Fim nulo.
// Não há booleano "is_current": a vigência é derivada das datas (decisão de 05/12).
public class VinculoTutela
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public string TutorId { get; set; } = "";
    public DateTimeOffset Inicio { get; set; }
    public DateTimeOffset? Fim { get; set; }
}
