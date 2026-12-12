using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Validation;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Auth.Commands.RefreshToken;

public sealed record RefreshTokenCommand(string RefreshToken) : ICommand<AuthTokens>;

public sealed class RefreshTokenCommandHandler(AuthSessionService sessions)
    : ICommandHandler<RefreshTokenCommand, AuthTokens>
{
    public Task<Result<AuthTokens>> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken) =>
        sessions.RotateAsync(command.RefreshToken, cancellationToken);
}

public sealed class RefreshTokenCommandValidator : IValidator<RefreshTokenCommand>
{
    public Task<IReadOnlyList<ErrorDetail>> ValidateAsync(RefreshTokenCommand command, CancellationToken cancellationToken)
    {
        List<ErrorDetail> errors = [];
        TextRules.Check(errors, nameof(command.RefreshToken), command.RefreshToken, AuthLimits.RefreshTokenMaxLength);
        return Task.FromResult<IReadOnlyList<ErrorDetail>>(errors);
    }
}
