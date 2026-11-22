using MenuLab.SharedKernel.Results;
using Microsoft.AspNetCore.Http;

namespace MenuLab.SharedKernel.Http;

/// <summary>Maps <see cref="Error"/>s to RFC 7807 problem responses.</summary>
public static class ResultHttpExtensions
{
    public static IResult ToProblem(this Error error) => error.Kind switch
    {
        ErrorKind.Validation => Microsoft.AspNetCore.Http.Results.ValidationProblem(
            error.Fields?.ToDictionary(f => f.Key, f => f.Value) ?? new Dictionary<string, string[]>(),
            detail: error.Message, extensions: Code(error)),
        ErrorKind.NotFound => Microsoft.AspNetCore.Http.Results.Problem(statusCode: StatusCodes.Status404NotFound, title: error.Message, extensions: Code(error)),
        ErrorKind.Conflict => Microsoft.AspNetCore.Http.Results.Problem(statusCode: StatusCodes.Status409Conflict, title: error.Message, extensions: Code(error)),
        ErrorKind.Forbidden => Microsoft.AspNetCore.Http.Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: error.Message, extensions: Code(error)),
        ErrorKind.Unauthorized => Microsoft.AspNetCore.Http.Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: error.Message, extensions: Code(error)),
        _ => Microsoft.AspNetCore.Http.Results.Problem(error.Message),
    };

    public static IResult ToHttp(this Result result) => result.IsSuccess ? Microsoft.AspNetCore.Http.Results.NoContent() : result.Error!.ToProblem();

    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
        => result.IsSuccess ? (onSuccess?.Invoke(result.Value) ?? Microsoft.AspNetCore.Http.Results.Ok(result.Value)) : result.Error!.ToProblem();

    private static Dictionary<string, object?> Code(Error error) => new() { ["code"] = error.Code };
}
