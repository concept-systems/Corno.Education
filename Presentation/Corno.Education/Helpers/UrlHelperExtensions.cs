using System.IO;
using System.Web;
using System.Web.Hosting;
using System.Web.Mvc;

namespace Corno.Education.Helpers;

public static class UrlHelperExtensions
{
    /// <summary>
    /// Returns a content URL with a version query string based on the file's last write time,
    /// so browsers fetch a new copy when the file is replaced on disk.
    /// </summary>
    public static string VersionedContent(this UrlHelper urlHelper, string contentPath, string fragment = null)
    {
        var contentUrl = urlHelper.Content(contentPath);
        var physicalPath = HostingEnvironment.MapPath(contentPath);
        var version = "0";

        if (!string.IsNullOrEmpty(physicalPath) && File.Exists(physicalPath))
            version = File.GetLastWriteTimeUtc(physicalPath).Ticks.ToString();

        var separator = contentUrl.Contains("?") ? "&" : "?";
        var result = contentUrl + separator + "v=" + HttpUtility.UrlEncode(version);

        if (string.IsNullOrEmpty(fragment))
            return result;

        return fragment.StartsWith("#") ? result + fragment : result + "#" + fragment;
    }
}
