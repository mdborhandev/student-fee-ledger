using System.Net;
using Npgsql;

namespace StudentFeeLedger.Api.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ApiException ex)
        {
            await WriteAsync(context, ex.StatusCode, new ErrorBody
            {
                Code = ex.Code,
                Message = ex.Message,
                Details = ex.Details
            });
        }
        catch (NpgsqlException ex)
        {
            _logger.LogError(ex, "Database error while handling {Path}", context.Request.Path);
            await WriteAsync(context, (int)HttpStatusCode.ServiceUnavailable, new ErrorBody
            {
                Code = "DATABASE_UNAVAILABLE",
                Message = "The database is currently unavailable. Please try again shortly."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error while handling {Path}", context.Request.Path);
            await WriteAsync(context, (int)HttpStatusCode.InternalServerError, new ErrorBody
            {
                Code = "INTERNAL_ERROR",
                Message = "An unexpected error occurred. Please contact support if it persists."
            });
        }
    }

    private static async Task WriteAsync(HttpContext context, int statusCode, ErrorBody body)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = body });
    }

    private class ErrorBody
    {
        public string Code { get; set; } = "ERROR";
        public string Message { get; set; } = string.Empty;
        public object? Details { get; set; }
    }
}
