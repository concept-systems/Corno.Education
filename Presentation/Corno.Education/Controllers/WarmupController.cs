using System.Linq;
using System.Web.Mvc;
using Corno.Data.Contexts;
using Corno.Globals.Constants;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Masters.Interfaces;

namespace Corno.Education.Controllers;

/// <summary>
/// Warm-up endpoint to run after app pool start so the first real user does not pay for
/// JIT, EF model compilation, view compilation, and DI. Call /warmup after deploy or IIS reset.
/// </summary>
[AllowAnonymous]
public class WarmupController : Controller
{
    /// <summary>
    /// Warms the app by touching the same code paths as the login page: DI (InstanceService),
    /// EF CornoContext (domain + Identity), and populates Instance cache.
    /// </summary>
    [HttpGet]
    public ActionResult Index()
    {
        try
        {
            // Warm CornoContext (InstanceService uses UnitOfWork -> CornoContext) and populate Instance cache
            var instanceService = Bootstrapper.Get<IInstanceService>();
            if (instanceService != null)
            {
                _ = instanceService.GetViewModelList(p => p.Status == StatusConstants.Active)
                    .OrderByDescending(p => p.Id)
                    .Take(1)
                    .ToList();
            }

            // Warm CornoContext Identity (Users) so first login doesn't pay for EF model compilation
            using (var ctx = new CornoContext())
            {
                _ = ctx.Users.Take(1).ToList();
            }
        }
        catch
        {
            // Still return 200 so IIS/load balancer marks the app as ready; warm-up best-effort
        }

        return Content("OK", "text/plain");
    }
}
