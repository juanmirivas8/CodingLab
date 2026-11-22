namespace MenuLab.SharedKernel.Results;

public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
    Unauthorized,
}

/// <summary>A failure a caller is expected to handle. <see cref="Fields"/> holds per-field messages for validation errors.</summary>
public sealed record Error(ErrorKind Kind, string Code, string Message, IReadOnlyDictionary<string, string[]>? Fields = null)
{
    public static Error Validation(IReadOnlyDictionary<string, string[]> fields, string message = "One or more fields are invalid.")
        => new(ErrorKind.Validation, "validation", message, fields);

    public static Error Validation(string field, string message)
        => Validation(new Dictionary<string, string[]> { [field] = [message] }, message);

    public static Error NotFound(string what = "resource") => new(ErrorKind.NotFound, "not_found", $"The {what} was not found.");

    public static Error Conflict(string code, string message) => new(ErrorKind.Conflict, code, message);

    public static Error Forbidden(string code = "forbidden", string message = "You are not allowed to do this.") => new(ErrorKind.Forbidden, code, message);

    public static Error Unauthorized(string code, string message) => new(ErrorKind.Unauthorized, code, message);
}
