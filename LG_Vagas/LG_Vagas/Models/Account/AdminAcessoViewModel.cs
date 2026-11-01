using System.ComponentModel.DataAnnotations;

namespace LG_Vagas.Models.Account;

public sealed class AdminAcessoViewModel
{
    [Required(ErrorMessage = "Informe o e-mail do administrador.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [Display(Name = "E-mail administrativo")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha.")]
    [DataType(DataType.Password)]
    [Display(Name = "Senha")]
    public string Senha { get; set; } = string.Empty;
}
