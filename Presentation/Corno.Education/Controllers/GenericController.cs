using System;
using System.Web;
using System.Web.Mvc;

namespace Corno.Education.Controllers;

[Authorize]
public class GenericController : BaseController
{
    protected override void HandleUnknownAction(string actionName)
    {
        Response.Cache.SetExpires(DateTime.UtcNow.AddDays(-1));
        Response.Cache.SetValidUntilExpires(false);
        Response.Cache.SetRevalidation(HttpCacheRevalidation.AllCaches);
        Response.Cache.SetCacheability(HttpCacheability.NoCache);
        Response.Cache.SetNoStore();

        View(actionName).ExecuteResult(ControllerContext);
    }
}
