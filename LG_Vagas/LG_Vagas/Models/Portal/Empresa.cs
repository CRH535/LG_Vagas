namespace LG_Vagas.Models.Portal;

public sealed class Empresa
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ProprietarioId { get; set; } = "";
    public string NomeFantasia { get; set; } = "";
    public string Nome { get; set; } = "";
}
