using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Account;
public sealed class TrocarSenhaForm
{
    [Required, DataType(DataType.Password), Display(Name="Senha atual")]
    public string SenhaAtual { get; set; } = "";
    [Required, StringLength(100, MinimumLength=12), DataType(DataType.Password), Display(Name="Nova senha")]
    public string NovaSenha { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(NovaSenha)), Display(Name="Confirme a nova senha")]
    public string Confirmacao { get; set; } = "";
}
