using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Validation;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Auth.Commands.Login;

/// <summary>Carries a password: the logging behavior never logs payloads, keep it that way.</summary>
public sealed record LoginCommand(string Email, string Password) : ICommand<AuthTokens>;

public sealed class LoginCommandHandler(IUserDirectory users, AuthSessionService sessions)
    : ICommandHandler<LoginCommand, AuthTokens>
{
    public async Task<Result<AuthTokens>> HandleAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        var user = await users.ValidateCredentialsAsync(command.Email, command.Password, cancellationToken);
        if (user.IsFailure)
            return Result.Failure<AuthTokens>(user.Error);

        return await sessions.StartSessionAsync(user.Value, cancellationToken);
    }
}

public sealed class LoginCommandValidator : IValidator<LoginCommand>
{
    public Task<IReadOnlyList<ErrorDetail>> ValidateAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        List<ErrorDetail> errors = [];
        TextRules.Check(errors, nameof(command.Email), command.Email, AuthLimits.EmailMaxLength);
        TextRules.Check(errors, nameof(command.Password), command.Password, AuthLimits.PasswordMaxLength);
        return Task.FromResult<IReadOnlyList<ErrorDetail>>(errors);
    }
}
