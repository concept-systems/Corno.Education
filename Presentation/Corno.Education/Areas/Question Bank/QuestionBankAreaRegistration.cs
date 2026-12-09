using System.Web.Mvc;

namespace Corno.Education.Areas.Question_Bank
{
    public class QuestionBankAreaRegistration : AreaRegistration
    {
        public override string AreaName => "Question Bank";

        public override void RegisterArea(AreaRegistrationContext context)
        {
            // Clean URL for the login page (no spaces) – used by Startup.Auth LoginPath
            context.MapRoute("Question_Bank_Login", "QuestionBank/Account/Login",
                new { controller = "Account", action = "Login" }
            );

            context.MapRoute("Question Bank_default", "Question Bank/{controller}/{action}/{id}",
                new { action = "Index", id = UrlParameter.Optional }
            );
        }
    }
}
