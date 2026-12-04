using Microsoft.AspNetCore.Identity;

namespace AssistenteMestre.Api.Features.Contas;

/// <summary>
/// Conta de um mestre. O e-mail é também o nome de usuário do Identity.
/// </summary>
public sealed class Usuario : IdentityUser<Guid>;
