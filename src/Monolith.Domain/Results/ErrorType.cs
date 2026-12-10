namespace Monolith.Domain.Results;

/// <summary>
/// Category of a failure. Lets the Presentation layer map to a transport status (HTTP) without the Domain or
/// Application knowing anything about HTTP.
/// </summary>
public enum ErrorType
{
    None = 0,
    Failure = 1,
    Validation = 2,
    NotFound = 3,
    Conflict = 4,
    Unauthorized = 5,
    Forbidden = 6
}
