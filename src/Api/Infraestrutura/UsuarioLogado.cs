using System.Security.Claims;

namespace AssistenteMestre.Api.Infraestrutura;

public static class UsuarioLogado
{
    /// <summary>
    /// Id do mestre logado. Toda consulta a dados de um mestre filtra por ele: é o
    /// isolamento da regra de negócio 1 (docs/domain.md).
    /// </summary>
    public static Guid IdDoMestre(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("Endpoint sem autenticação pedindo o id do mestre.");
}
