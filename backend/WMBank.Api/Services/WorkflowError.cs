using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace WMBank.Api.Services;

public sealed class WorkflowError(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed class WorkflowErrorFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var error = context.Exception as WorkflowError;
        if (context.Exception is DbUpdateConcurrencyException or
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } })
            error = new WorkflowError("Record changed. Refresh before trying again.", 409);
        if (error is null) return;
        context.Result = new ObjectResult(new ProblemDetails { Title = error.Message, Status = error.Status })
            { StatusCode = error.Status };
        context.ExceptionHandled = true;
    }
}
