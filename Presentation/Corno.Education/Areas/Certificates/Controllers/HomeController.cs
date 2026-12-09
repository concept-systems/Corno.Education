using System.Web.Mvc;
using Corno.Education.Controllers;

namespace Corno.Education.Areas.Certificates.Controllers;

[Authorize]
public class HomeController : CornoController
{
    private const string IndexViewPath = "~/Areas/Certificates/Views/Home/Index.cshtml";

    public ActionResult Index()
    {
        return View(IndexViewPath);
    }
}
