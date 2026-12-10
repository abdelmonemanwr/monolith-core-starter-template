using Microsoft.AspNetCore.Mvc.ModelBinding;
using Monolith.Application.Common.Constants;
using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.Api.Errors;

/// <summary>Converts MVC model-binding failures ([ApiController] automatic 400s) into the same validation <see cref="Error"/> the pipeline produces.</summary>
public static class ModelStateErrors
{
    private const string JsonPathPrefix = "$.";
    private const string JsonRoot = "$";
    private const string GenericInvalid = "The value is invalid.";

    public static Error ToError(ModelStateDictionary modelState)
    {
        var details = new List<ErrorDetail>();

        foreach (var (key, entry) in modelState)
        {
            if (entry is null) continue;

            foreach (var modelError in entry.Errors)
            {
                // An attached exception means a binder/serializer failure whose message names CLR types and
                // paths; replace it rather than leak internals to clients.
                var message = modelError.Exception is null && !string.IsNullOrWhiteSpace(modelError.ErrorMessage)
                    ? modelError.ErrorMessage
                    : GenericInvalid;

                details.Add(new ErrorDetail(NormalizeField(key), ErrorCodes.Validation.Invalid, message));
            }
        }

        return Error.Validation(ErrorCodes.General.Validation, ValidationDefaults.Summary, details);
    }

    private static string NormalizeField(string key) =>
        key == JsonRoot ? string.Empty
        : key.StartsWith(JsonPathPrefix, StringComparison.Ordinal) ? key[JsonPathPrefix.Length..]
        : key;
}
