using System.Net;
using System.Web;
using System.Web.Mvc;
using Corno.Education.Models;

namespace Corno.Education.Controllers;

public class ErrorController : Controller
{
    /// <summary>
    /// Direct navigation to /Error is forbidden — redirect to the generic error page.
    /// </summary>
    public ActionResult Index()
    {
        var model = ErrorViewModel.From(
            new HttpException(403, "Direct access to the error page is not allowed."),
            403, "Error", "Index",
            Request?.Url?.ToString());
        return View("Error", model);
    }

    /// <summary>
    /// Handles all unhandled exceptions (HTTP 500 and similar).
    /// Invoked from <see cref="MvcApplication.Application_Error"/>.
    /// </summary>
    public ViewResult GenericError(ErrorViewModel model)
    {
        ViewBag.Title = model?.Title ?? "Error";
        Response.StatusCode = model?.StatusCode > 0 ? model.StatusCode : (int)HttpStatusCode.InternalServerError;
        return View("Error", model ?? new ErrorViewModel
        {
            StatusCode        = (int)HttpStatusCode.InternalServerError,
            StatusDescription = "Internal Server Error",
            Title             = "Something Went Wrong",
            Message           = "An unexpected error occurred."
        });
    }

    /// <summary>
    /// Handles HTTP 404 Not Found errors.
    /// Invoked from <see cref="MvcApplication.Application_Error"/>.
    /// </summary>
    public ViewResult NotFound(ErrorViewModel model)
    {
        ViewBag.Title = "Page Not Found";
        Response.StatusCode = (int)HttpStatusCode.NotFound;
        return View("Error", model ?? new ErrorViewModel
        {
            StatusCode        = (int)HttpStatusCode.NotFound,
            StatusDescription = "Not Found",
            Title             = "Page Not Found",
            Message           = "The page you requested could not be found."
        });
    }
}