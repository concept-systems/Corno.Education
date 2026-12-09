using System.Web.Mvc;

namespace Corno.Education.Areas.Certificates;

public class CertificatesAreaRegistration : AreaRegistration
{
    public override string AreaName => "Certificates";

    public override void RegisterArea(AreaRegistrationContext context)
    {
        context.MapRoute(
            "Certificates_default",
            "Certificates/{controller}/{action}/{id}",
            new { action = "Index", id = UrlParameter.Optional }
        );
    }
}
