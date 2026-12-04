using Microsoft.AspNetCore.Identity;

namespace AssistenteMestre.Api.Features.Contas;

/// <summary>
/// Mensagens do Identity que o mestre pode ver no cadastro. As demais seguem em inglês,
/// porque não ocorrem com as regras atuais.
/// </summary>
public sealed class ErrosIdentityEmPortugues : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => new()
    {
        Code = nameof(PasswordTooShort),
        Description = $"A senha precisa ter pelo menos {length} caracteres.",
    };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => new()
    {
        Code = nameof(PasswordRequiresUniqueChars),
        Description = $"A senha precisa ter pelo menos {uniqueChars} caracteres diferentes.",
    };

    public override IdentityError DuplicateEmail(string email) => new()
    {
        Code = nameof(DuplicateEmail),
        Description = "Já existe uma conta com este e-mail.",
    };

    public override IdentityError DuplicateUserName(string userName) => new()
    {
        Code = nameof(DuplicateUserName),
        Description = "Já existe uma conta com este e-mail.",
    };

    public override IdentityError InvalidEmail(string? email) => new()
    {
        Code = nameof(InvalidEmail),
        Description = "E-mail inválido.",
    };
}
