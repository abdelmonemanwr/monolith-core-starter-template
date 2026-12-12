using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Validation;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Auth.Commands.RevokeRefreshToken;

/// <summary>Logout: ends the whole session (every token in the family), not just the presented token.</summary>
public sealed record RevokeRefreshTokenCommand(string RefreshToken) : ICommand;

public sealed class RevokeRefreshTokenCommandHandler(AuthSessionService sessions) : ICommandHandler<RevokeRefreshTokenCommand>
{
    public Task<Result> HandleAsync(RevokeRefreshTokenCommand command, CancellationToken cancellationToken) =>
        sessions.RevokeAsync(command.RefreshToken, cancellationToken);
}

public sealed class RevokeRefreshTokenCommandValidator : IValidator<RevokeRefreshTokenCommand>
{
    public Task<IReadOnlyList<ErrorDetail>> ValidateAsync(RevokeRefreshTokenCommand command, CancellationToken cancellationToken)
    {
        List<ErrorDetail> errors = [];
        TextRules.Check(errors, nameof(command.RefreshToken), command.RefreshToken, AuthLimits.RefreshTokenMaxLength);
        return Task.FromResult<IReadOnlyList<ErrorDetail>>(errors);
    }
}
