namespace StudentFeeLedger.Api.Middleware;

/// <summary>
/// Throw to return a controlled HTTP status + code + message to the client.
/// </summary>
public class ApiException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }
    public object? Details { get; }

    public ApiException(int statusCode, string code, string message, object? details = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Details = details;
    }

    public static ApiException BadRequest(string code, string message, object? details = null) =>
        new(StatusCodes.Status400BadRequest, code, message, details);

    public static ApiException NotFound(string code, string message) =>
        new(StatusCodes.Status404NotFound, code, message);

    public static ApiException Conflict(string code, string message) =>
        new(StatusCodes.Status409Conflict, code, message);

    public static ApiException Unprocessable(string code, string message, object? details = null) =>
        new(StatusCodes.Status422UnprocessableEntity, code, message, details);
}
