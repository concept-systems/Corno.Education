using System.ComponentModel;

namespace Corno.Education.Areas.Certificates.Config;

public enum CertificateType
{
    [Description("Verification Certificate")]
    Verification = 1,
    [Description("Provisional Certificate")]
    Provisional = 2,
    [Description("Language Certificate")]
    Language = 3,
    [Description("Backlog Certificate")]
    Backlog = 4,
    [Description("Conversion Certificate")]
    Conversion = 5,
    [Description("First Attempt Certificate")]
    FirstAttempt = 6,
    [Description("Malpractices Certificate")]
    Malpractices = 7
}

public static class CertificateTypeHelper
{
    public static string GetDisplayName(CertificateType type)
    {
        var field = type.GetType().GetField(type.ToString());
        var attr = field?.GetCustomAttributes(typeof(DescriptionAttribute), false);
        if (attr != null && attr.Length > 0)
            return ((DescriptionAttribute)attr[0]).Description;
        return type.ToString();
    }
}
