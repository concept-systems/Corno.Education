using System.Web.Mvc;
using System.Web.Routing;
using Corno.Education.AreaLib;

namespace Corno.Education;

public static class RouteConfig
{
    public static void RegisterRoutes(RouteCollection routes)
    {
        routes.IgnoreRoute("{resource}.axd/{*pathInfo}");
        routes.IgnoreRoute("{resource}.aspx/{*pathInfo}");
        routes.IgnoreRoute("{*allaspx}", new { allaspx = @".*(CrystalImageHandler).*" });

        // Warm-up route
        routes.MapRoute(
            name: "Warmup",
            url: "warmup",
            defaults: new { controller = "Warmup", action = "Index" }
        );

        // Default route (non-area controllers only — namespace constraint prevents ambiguity with area HomeControllers)
        routes.MapRoute(
            name: "Default",
            url: "{controller}/{action}/{id}",
            defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional },
            namespaces: ["Corno.Education.Controllers"]
        );
    }

    /*public static void RegisterRoutes(RouteCollection routes)
    {
        //var settings = new FriendlyUrlSettings();
        //settings.AutoRedirectMode = RedirectMode.Permanent;
        //routes.EnableFriendlyUrls(settings);
        routes.IgnoreRoute("{resource}.axd/{*pathInfo}");
        routes.IgnoreRoute("{resource}.aspx/{*pathInfo}");
        routes.IgnoreRoute("{*allaspx}", new { allaspx = @".*(CrystalImageHandler).*" });
        // Warm-up route: call /warmup after app pool start so first user doesn't pay for cold start (JIT, EF, views)
        routes.MapRoute("Warmup", "warmup", new { controller = "Warmup", action = "Index" });
        routes.MapAreas("{controller}/{action}/{id}",
            "Areas",
            ["Admin", "Account", "Masters", "Paper Setting", "Question Bank", "Online Education", "PhD", "Bos", "Transactions", "Reports", "Api"
            ]);

        routes.MapRootArea("{controller}/{action}/{id}",
            "Areas",
            new {controller = "Home", action = "Index", id = ""});

        //routes.MapRoute(
        //        name: "Default",
        //        url: "{controller}/{action}/{id}",
        //        defaults: new { action = "Index", id = UrlParameter.Optional }

        //);
    }*/
}