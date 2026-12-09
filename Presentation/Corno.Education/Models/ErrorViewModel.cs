using System;
using System.Collections.Generic;
using System.Net;

namespace Corno.Education.Models;

/// <summary>
/// View model used by the Error page to display structured error information.
/// </summary>
public class ErrorViewModel
{
    /// <summary>HTTP status code (e.g. 404, 500).</summary>
    public int StatusCode { get; set; }

    /// <summary>Human-readable HTTP status description (e.g. "Not Found").</summary>
    public string StatusDescription { get; set; }

    /// <summary>Short title shown as the page heading.</summary>
    public string Title { get; set; }

    /// <summary>The primary exception message.</summary>
    public string Message { get; set; }

    /// <summary>Full stack trace of the outermost exception.</summary>
    public string StackTrace { get; set; }

    /// <summary>MVC controller that was being handled when the error occurred.</summary>
    public string Controller { get; set; }

    /// <summary>MVC action that was being handled when the error occurred.</summary>
    public string Action { get; set; }

    /// <summary>The URL that triggered the error.</summary>
    public string RequestUrl { get; set; }

    /// <summary>Time the error occurred (UTC).</summary>
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Flattened chain of inner-exception messages (excluding the outermost one).
    /// </summary>
    public IReadOnlyList<string> InnerExceptionMessages { get; set; } = Array.Empty<string>();

    // -----------------------------------------------------------------------
    // Derived helpers used by the view
    // -----------------------------------------------------------------------

    /// <summary>Returns a Font Awesome icon class appropriate for the status code.</summary>
    public string IconClass
    {
        get
        {
            return StatusCode switch
            {
                400 => "fa fa-exclamation-circle",
                401 => "fa fa-lock",
                403 => "fa fa-ban",
                404 => "fa fa-search",
                408 => "fa fa-clock-o",
                500 => "fa fa-bug",
                503 => "fa fa-wrench",
                _   => "fa fa-exclamation-triangle"
            };
        }
    }

    /// <summary>Bootstrap contextual colour class for the status code.</summary>
    public string AlertClass
    {
        get
        {
            return StatusCode switch
            {
                >= 500 => "danger",
                >= 400 => "warning",
                _      => "info"
            };
        }
    }

    // -----------------------------------------------------------------------
    // Factory helpers
    // -----------------------------------------------------------------------

    /// <summary>
    /// Builds an <see cref="ErrorViewModel"/> from a raw exception and request context.
    /// </summary>
    public static ErrorViewModel From(Exception exception, int statusCode,
        string controller, string action, string requestUrl)
    {
        // Resolve a friendly HTTP status description
        string statusDescription;
        try { statusDescription = ((HttpStatusCode)statusCode).ToString().Replace("_", " "); }
        catch { statusDescription = "Error"; }

        // Collect inner-exception message chain
        var innerMessages = new List<string>();
        var inner = exception?.InnerException;
        while (inner != null)
        {
            innerMessages.Add(inner.Message);
            inner = inner.InnerException;
        }

        return new ErrorViewModel
        {
            StatusCode           = statusCode,
            StatusDescription    = statusDescription,
            Title                = statusCode == 404 ? "Page Not Found" : "Something Went Wrong",
            Message              = exception?.Message ?? "An unexpected error occurred.",
            StackTrace           = exception?.StackTrace,
            Controller           = controller,
            Action               = action,
            RequestUrl           = requestUrl,
            OccurredAt           = DateTime.UtcNow,
            InnerExceptionMessages = innerMessages.AsReadOnly()
        };
    }
}
