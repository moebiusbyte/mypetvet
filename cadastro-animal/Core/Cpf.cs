namespace CadastroAnimal.Core;

public static class Cpf
{
    // Deixa só os dígitos: "529.982.247-25" -> "52998224725".
    public static string Normalizar(string? cpf) => new((cpf ?? "").Where(char.IsDigit).ToArray());

    // Valida os dois dígitos verificadores. Recusa sequências repetidas como 111.111.111-11.
    public static bool Valido(string cpf)
    {
        if (cpf.Length != 11 || !cpf.All(char.IsDigit) || cpf.Distinct().Count() == 1) return false;

        int Dv(int tamanho)
        {
            var soma = 0;
            for (var i = 0; i < tamanho; i++) soma += (cpf[i] - '0') * (tamanho + 1 - i);
            var resto = soma * 10 % 11;
            return resto == 10 ? 0 : resto;
        }

        return Dv(9) == cpf[9] - '0' && Dv(10) == cpf[10] - '0';
    }
}
