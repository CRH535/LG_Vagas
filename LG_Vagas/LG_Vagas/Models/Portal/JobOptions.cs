namespace LG_Vagas.Models.Portal;

public static class JobOptions
{
    public static IReadOnlyList<string> Modalidades { get; } = Array.AsReadOnly(new[] { "Presencial", "Híbrido", "Remoto" });
    public static IReadOnlyList<string> Contratos { get; } = Array.AsReadOnly(new[] { "CLT", "PJ", "Estágio", "Temporário", "Outro" });
}
