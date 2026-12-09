using System.Web.Mvc;
using Corno.Education.Controllers;

namespace Corno.Education.Areas.Question_Bank.Controllers;

[Authorize]
public class HomeController : CornoController
{
    private const string IndexViewPath = "~/Areas/Question Bank/Views/Home/Index.cshtml";

    public ActionResult Index()
    {
        return View(IndexViewPath);
    }
}
