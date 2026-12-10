namespace Monolith.Api.Contracts.Responses;

/// <param name="Code">Stable machine-readable code (see <c>ErrorCodes</c>); clients branch on this.</param>
/// <param name="Message">Human-readable text; will be localized in Part 2.</param>
/// <param name="Field">Offending request field for validation errors, otherwise null.</param>
public sealed record ApiError(string Code, string Message, string? Field = null);
