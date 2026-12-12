using Microsoft.AspNetCore.Mvc;
using Monolith.Api.Authorization;
using Monolith.Api.Constants;
using Monolith.Api.Contracts.Responses;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Common.Constants;
using Monolith.Application.Features.Media.Commands.UploadMedia;
using Monolith.Domain.Constants;
using Monolith.Domain.Enums;

namespace Monolith.Api.Controllers;

[Route(ApiRoutes.Media.Controller)]
public sealed class MediaController(ICommandHandler<UploadMediaCommand, StoredFile> uploadHandler) : ApiControllerBase
{
    /// <summary>Multipart upload: form fields <c>file</c> and <c>category</c> (<c>Image</c> | <c>Document</c>).</summary>
    [HttpPost]
    [HasPermission(Permissions.Media.Upload)]
    [RequestSizeLimit(StorageLimits.MaxRequestBodyBytes)] // hard ceiling at the transport; per-category limits are enforced by the policy
    [ProducesResponseType<ApiResponse<StoredFile>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] MediaCategory category, CancellationToken ct)
    {
        // The client's file name is passed only so the policy can read its extension; it is never used as a path.
        await using var content = file.OpenReadStream();
        return ToActionResult(await uploadHandler.HandleAsync(
            new UploadMediaCommand(content, file.FileName, file.ContentType, category), ct));
    }
}
