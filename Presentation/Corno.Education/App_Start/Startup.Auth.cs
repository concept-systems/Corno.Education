using System;
using System.Configuration;
using System.Web;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using Microsoft.Owin;
using Microsoft.Owin.Security.Cookies;
using Owin;

namespace Corno.Education;

/*public partial class Startup
{
    private readonly UrlHelper _url = new UrlHelper(HttpContext.Current.Request.RequestContext);

    // For more information on configuring authentication, please visit http://go.microsoft.com/fwlink/?LinkId=301864
    public void ConfigureAuth(IAppBuilder app)
    {
        // Determine login path: set UseQuestionBankLogin=true in Web.config <appSettings> to use the
        // new Question Bank login page; leave false (or omit) to keep the original Admin login page.
        var useQbLogin = string.Equals(
            ConfigurationManager.AppSettings["UseQuestionBankLogin"], "true",
            StringComparison.OrdinalIgnoreCase);

        // Use hardcoded paths — UrlHelper cannot be used here because HttpContext.Current
        // is null during OWIN startup (no HTTP request context exists yet).
        var loginPath1 = useQbLogin
            ? new PathString("/QuestionBank/Account/Login")
            : new PathString("/Admin/Account/Login");
        var loginPath = new PathString(_url.Action("Login", "Account", new { area = "Admin", controller = "Account" }));

        // Enable the application to use a cookie to store information for the signed in user
        app.UseCookieAuthentication(new CookieAuthenticationOptions
        {
            AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
            LoginPath = loginPath,
            ExpireTimeSpan = TimeSpan.FromMinutes(40),
            SlidingExpiration = true,
        });

        // Use a cookie to temporarily store information about a user logging in with a third party login provider
        app.UseExternalSignInCookie(DefaultAuthenticationTypes.ExternalCookie);

        // Uncomment the following lines to enable logging in with third party login providers
        //app.UseMicrosoftAccountAuthentication(
        //    clientId: "",
        //    clientSecret: "");

        //app.UseTwitterAuthentication(
        //   consumerKey: "",
        //   consumerSecret: "");

        //app.UseFacebookAuthentication(
        //   appId: "",
        //   appSecret: "");

        app.UseGoogleAuthentication(
            "97953975135-ho9pkaqbvu8il0e8q9c66fma71qlgpp3.apps.googleusercontent.com",
            "OoUWjgplBtCX9jI6nDrRX-EY");

        app.MapSignalR();
    }
}*/

public partial class Startup
{
    // For more information on configuring authentication, please visit http://go.microsoft.com/fwlink/?LinkId=301864
    public void ConfigureAuth(IAppBuilder app)
    {
        var useQbLogin = string.Equals(
            ConfigurationManager.AppSettings["UseQuestionBankLogin"], "true",
            StringComparison.OrdinalIgnoreCase);

        // Use hardcoded paths — UrlHelper cannot be used here because HttpContext.Current
        // is null during OWIN startup (no HTTP request context exists yet).
        var loginPath = useQbLogin
            ? new PathString("/QuestionBank/Account/Login")
            : new PathString("/Admin/Account/Login");

        // Use hardcoded path — UrlHelper cannot be used here because HttpContext.Current
        // is null during OWIN startup (no HTTP request context exists yet).
        app.UseCookieAuthentication(new CookieAuthenticationOptions
        {
            AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
            LoginPath = loginPath,//new PathString("/Admin/Account/Login"),
            ExpireTimeSpan = TimeSpan.FromMinutes(40),
            SlidingExpiration = true,
        });

        // Use a cookie to temporarily store information about a user logging in with a third party login provider
        app.UseExternalSignInCookie(DefaultAuthenticationTypes.ExternalCookie);

        app.UseGoogleAuthentication(
            "97953975135-ho9pkaqbvu8il0e8q9c66fma71qlgpp3.apps.googleusercontent.com",
            "OoUWjgplBtCX9jI6nDrRX-EY");

        app.MapSignalR();
    }
}