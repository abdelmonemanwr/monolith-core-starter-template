using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Validation;
using Monolith.Domain.Constants;
using Monolith.Domain.Enums;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Media.Commands.UploadMedia;

/// <param name="Content">Readable and seekable; the caller owns and disposes it.</param>
/// <param name="FileName">Client-supplied name; only its extension is read, it never reaches the file system.</param>
/// <param name="ContentType">Client-declared content type; must agree with the extension and the file's signature.</param>
/// <param name="Category">Upload category; selects the validation rules and storage folder.</param>
public sealed record UploadMediaCommand(Stream Content, string FileName, string ContentType, MediaCategory Category)
    : ICommand<StoredFile>;

public sealed class UploadMediaCommandHandler(MediaUploadPolicy policy, IFileStorageService storage)
    : ICommandHandler<UploadMediaCommand, StoredFile>
{
    public async Task<Result<StoredFile>> HandleAsync(UploadMediaCommand command, CancellationToken cancellationToken)
    {
        var plan = policy.Plan(command.Category, command.FileName, command.ContentType);
        if (plan.IsFailure)
            return Result.Failure<StoredFile>(plan.Error);

        var inspection = policy.Inspect(plan.Value, command.Content);
        if (inspection.IsFailure)
            return Result.Failure<StoredFile>(inspection.Error);

        return await storage.SaveAsync(
            new FileSaveRequest(command.Content, plan.Value.Category, plan.Value.StoredFileName, plan.Value.Type.ContentType),
            cancellationToken);
    }
}

public sealed class UploadMediaCommandValidator : IValidator<UploadMediaCommand>
{
    public Task<IReadOnlyList<ErrorDetail>> ValidateAsync(UploadMediaCommand command, CancellationToken cancellationToken)
    {
        List<ErrorDetail> errors = [];
        TextRules.Check(errors, nameof(command.FileName), command.FileName, StorageLimits.FileNameMaxLength);
        TextRules.Check(errors, nameof(command.ContentType), command.ContentType, StorageLimits.ContentTypeMaxLength);

        if (!Enum.IsDefined(command.Category))
            errors.Add(new ErrorDetail(nameof(command.Category), ErrorCodes.Validation.Invalid, "The media category is invalid."));

        if (command.Content is not { CanRead: true, CanSeek: true })
            errors.Add(new ErrorDetail(nameof(command.Content), ErrorCodes.Validation.Invalid, "The file content must be a readable, seekable stream."));

        return Task.FromResult<IReadOnlyList<ErrorDetail>>(errors);
    }
}
