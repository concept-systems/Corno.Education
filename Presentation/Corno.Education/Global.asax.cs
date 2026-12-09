using System;
using System.Configuration;
using System.Net;
using System.Threading;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using Corno.Education.AreaLib;
using Corno.Education.Areas.Admin.Controllers;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Services.Bootstrapper;
using Unity;
using Unity.Injection;

namespace Corno.Education;

public class MvcApplication : HttpApplication
{
    protected void Application_Start()
    {
        // Defer Telerik Reporting registration to avoid slowing application startup (runs on first report request or in background)
        RegisterTelerikReportingDeferred();
        ViewEngines.Engines.Clear();
        ViewEngines.Engines.Add(new AreaViewEngine());

        AreaRegistration.RegisterAllAreas();

        //WebApiConfig.Register(GlobalConfiguration.Configuration);

        FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
        RouteConfig.RegisterRoutes(RouteTable.Routes);
        BundleConfig.RegisterBundles(BundleTable.Bundles);

        //BootstrapEditorTemplatesConfig.RegisterBundles();
        //Setup DI
        Bootstrapper.Initialise();
        AutoMapperConfig.RegisterMappings();

        // Telerik Reporting
        //ReportsControllerConfiguration.RegisterRoutes(GlobalConfiguration.Configuration);

        // Set Connection String
        GlobalVariables.ConnectionString =
            ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
        GlobalVariables.ConnectionStringExamServer =
            ConfigurationManager.ConnectionStrings["CoreContext"].ConnectionString;

        // Special case for login page. otherwise login page gets problematic.
        GlobalVariables.Container.RegisterType<AccountController>(new InjectionConstructor());
        GlobalVariables.Container.RegisterType<Corno.Education.Areas.Question_Bank.Controllers.AccountController>(new InjectionConstructor());

        // Warm-up: so first user doesn't pay for cold start. Option A: set WarmupBaseUrl in Web.config (e.g. http://localhost).
        // Option B (production): IIS Application Initialization - set "Preload Enabled" on app pool and add initialization URL https://yoursite/yourapp/warmup.
        TriggerWarmupDeferred();
    }

    private static void TriggerWarmupDeferred()
    {
        var baseUrl = ConfigurationManager.AppSettings["WarmupBaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl)) return;

        baseUrl = baseUrl.TrimEnd('/');
        var virtualPath = HttpRuntime.AppDomainAppVirtualPath.Trim('/');
        var warmupUrl = string.IsNullOrEmpty(virtualPath) ? $"{baseUrl}/warmup" : $"{baseUrl}/{virtualPath}/warmup";

        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                Thread.Sleep(3000); // Let the app finish starting
                using var client = new WebClient();
                client.Headers["User-Agent"] = "Warmup/1.0";
                client.DownloadString(warmupUrl);
            }
            catch
            {
                // Best-effort; IIS Application Initialization or manual /warmup can still be used
            }
        });
    }

    private static void RegisterTelerikReportingDeferred()
    {
        var config = System.Web.Http.GlobalConfiguration.Configuration;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                Telerik.Reporting.Services.WebApi.ReportsControllerConfiguration.RegisterRoutes(config);
            }
            catch
            {
                // Ignore; reports will fail until app restart or next registration attempt.
            }
        });
    }

    protected void Application_Error(object sender, EventArgs e)
    {
        var httpContext = ((MvcApplication)sender).Context;

        // Resolve MVC route data to get the controller/action that caused the error
        var currentController = string.Empty;
        var currentAction     = string.Empty;
        var currentRouteData  = RouteTable.Routes.GetRouteData(new HttpContextWrapper(httpContext));

        if (currentRouteData != null)
        {
            if (!string.IsNullOrEmpty(currentRouteData.Values["controller"]?.ToString()))
                currentController = currentRouteData.Values["controller"].ToString();

            if (!string.IsNullOrEmpty(currentRouteData.Values["action"]?.ToString()))
                currentAction = currentRouteData.Values["action"].ToString();
        }

        var exception    = Server.GetLastError();
        var requestUrl   = httpContext.Request?.Url?.ToString();
        var routeData    = new RouteData();
        var action       = "GenericError";
        var statusCode   = 500;

        if (exception is HttpException httpException)
        {
            statusCode = httpException.GetHttpCode();
            if (statusCode == 404)
                action = "NotFound";
        }

        // Build the structured view model used by the Error page
        var errorModel = Models.ErrorViewModel.From(
            exception, statusCode, currentController, currentAction, requestUrl);

        httpContext.ClearError();
        httpContext.Response.Clear();
        httpContext.Response.StatusCode             = statusCode;
        httpContext.Response.TrySkipIisCustomErrors = true;

        routeData.Values["controller"] = "Error";
        routeData.Values["action"]     = action;
        routeData.Values["model"]      = errorModel;

        try
        {
            IController errorController = new ErrorController();
            var wrapper = new HttpContextWrapper(httpContext);
            var rc      = new RequestContext(wrapper, routeData);
            errorController.Execute(rc);
        }
        catch
        {
            // Fallback: if the Error view itself cannot be rendered (e.g. view file missing),
            // write a minimal but readable HTML error page directly to the response.
            httpContext.Response.ContentType = "text/html; charset=utf-8";
            httpContext.Response.Write($@"<!DOCTYPE html>
                                            <html>
                                            <head><meta charset='utf-8'><title>Error {statusCode}</title>
                                            <style>
                                              body{{font-family:sans-serif;background:#f5f5f5;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0}}
                                              .card{{background:#fff;border-radius:6px;box-shadow:0 2px 16px rgba(0,0,0,.12);padding:40px 48px;max-width:640px;width:100%}}
                                              h1{{font-size:72px;margin:0 0 8px;color:#d9534f}}
                                              h2{{margin:0 0 24px;color:#333;font-size:22px}}
                                              .msg{{background:#fdf2f2;border-left:4px solid #d9534f;padding:12px 16px;border-radius:3px;word-break:break-word;margin-bottom:16px}}
                                              pre{{background:#f9f9f9;border:1px solid #ddd;padding:12px;border-radius:3px;font-size:11px;max-height:300px;overflow:auto;white-space:pre-wrap;word-break:break-all}}
                                              .btn{{display:inline-block;padding:8px 20px;border-radius:4px;text-decoration:none;background:#337ab7;color:#fff;margin-top:16px}}
                                            </style></head>
                                            <body><div class='card'>
                                              <h1>{statusCode}</h1>
                                              <h2>{WebUtility.HtmlEncode(errorModel.Title)}</h2>
                                              <div class='msg'>{WebUtility.HtmlEncode(errorModel.Message)}</div>
                                              {(errorModel.StackTrace != null ? $"<pre>{WebUtility.HtmlEncode(errorModel.StackTrace)}</pre>" : "")}
                                              <a class='btn' href='javascript:history.back()'>&#8592; Go Back</a>
                                            </div></body></html>");
        }
        finally
        {
            // Signal ASP.NET that the request is fully handled. Without this, IIS native modules
            // (e.g. DirectoryListingModule) can still intercept the request for directory URLs
            // like "/" and replace the custom error response with their own 403.14 page.
            httpContext.ApplicationInstance.CompleteRequest();
        }
    }

    //public static void RegisterGlobalFilters(GlobalFilterCollection filters)
    //{
    //    filters.Add(new DisableCache());
    //}

    protected void Application_BeginRequest()
    {
        var culture = new System.Globalization.CultureInfo("en-GB");
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }

    protected void Session_Start(object sender, EventArgs e)
    {
    }

    protected void Session_End(object sender, EventArgs e)
    {
        try
        {
            // User is not available in Session_End (no HTTP context at this point).
            // Clear session data entirely when the session expires.
            Session.Clear();
        }
        catch
        {
            // ignored
        }
    }

    /*protected void Application_AcquireRequestState(object sender, EventArgs e)
    {
        // Check if the session has ended
        if (HttpContext.Current.Session != null && Session["UserSession"] != null) 
            return;
        if (HttpContext.Current.Request.Url.AbsolutePath != "/Account/Login")
            HttpContext.Current.Response.Redirect("~/Account/Login");
    }*/

    public class DisableCache : ActionFilterAttribute
    {
        public override void OnResultExecuting(ResultExecutingContext filterContext)
        {
            filterContext.HttpContext.Response.Cache.SetExpires(DateTime.UtcNow.AddDays(-1));
            filterContext.HttpContext.Response.Cache.SetValidUntilExpires(false);
            filterContext.HttpContext.Response.Cache.SetRevalidation(HttpCacheRevalidation.AllCaches);
            filterContext.HttpContext.Response.Cache.SetCacheability(HttpCacheability.NoCache);
            filterContext.HttpContext.Response.Cache.SetNoStore();
        }
    }
}