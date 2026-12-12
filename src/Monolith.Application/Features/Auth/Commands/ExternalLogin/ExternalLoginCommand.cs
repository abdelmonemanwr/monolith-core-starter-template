using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Validation;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Auth.Commands.ExternalLogin;

/// <param name="Provider">Matches <see cref="IExternalIdentityProvider.Name"/>.</param>
/// <param name="Credential">Provider-issued proof (ID token / authorization code); validated by the provider implementation.</param>
public sealed record ExternalLoginCommand(string Provider, string Credential) : ICommand<AuthTokens>;

public sealed class ExternalLoginCommandHandler(
    IEnumerable<IExternalIdentityProvider> providers,
    IUserDirectory users,
    AuthSessionService sessions) : ICommandHandler<ExternalLoginCommand, AuthTokens>
{
    public async Task<Result<AuthTokens>> HandleAsync(ExternalLoginCommand command, CancellationToken cancellationToken)
    {
        var provider = providers.FirstOrDefault(p => string.Equals(p.Name, command.Provider, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
            return AuthErrors.UnknownProvider;

        var external = await provider.AuthenticateAsync(command.Credential, cancellationToken);
        if (external.IsFailure)
            return Result.Failure<AuthTokens>(external.Error);

        var user = await users.ResolveExternalAsync(external.Value, cancellationToken);
        if (user.IsFailure)
            return Result.Failure<AuthTokens>(user.Error);

        return await sessions.StartSessionAsync(user.Value, cancellationToken);
    }
}

public sealed class ExternalLoginCommandValidator : IValidator<ExternalLoginCommand>
{
    public Task<IReadOnlyList<ErrorDetail>> ValidateAsync(ExternalLoginCommand command, CancellationToken cancellationToken)
    {
        List<ErrorDetail> errors = [];
        TextRules.Check(errors, nameof(command.Provider), command.Provider, AuthLimits.ProviderMaxLength);
        TextRules.Check(errors, nameof(command.Credential), command.Credential, AuthLimits.ExternalCredentialMaxLength);
        return Task.FromResult<IReadOnlyList<ErrorDetail>>(errors);
    }
}
