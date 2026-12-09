using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using Corno.Logger;

namespace Corno.Services.Corno.Question_Bank;

/// <summary>
/// Renders MathML blocks to PNG via Wiris so document engines (Telerik, etc.) can embed equations as images.
/// Independent of DevExpress.
/// </summary>
public static class MathMlImageHelper
{
    private static readonly Regex MathRegex = new(
        @"<math\b[^>]*>.*?</math>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string ReplaceMathMlWithImages(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html;

        return MathRegex.Replace(html, match =>
        {
            var mathMl = match.Value;
            var pngBytes = RenderMathMlToPng(mathMl);
            if (pngBytes == null || pngBytes.Length == 0)
                return mathMl;

            // Prefer a temp file path: Telerik HtmlFormatProvider often drops data: URIs on import.
            // DevExpress also accepts file paths; base64 remains a fallback for other callers.
            try
            {
                var tempPath = Path.Combine(Path.GetTempPath(), "mathml-" + Guid.NewGuid().ToString("N") + ".png");
                System.IO.File.WriteAllBytes(tempPath, pngBytes);
                // file:/// URI is more reliably imported by Telerik HtmlFormatProvider than bare paths/data URIs.
                var fileUri = new Uri(tempPath).AbsoluteUri;
                return $"<img src=\"{fileUri}\" alt=\"equation\" />";
            }
            catch (Exception ex)
            {
                LogHandler.LogError(ex);
                var base64 = Convert.ToBase64String(pngBytes);
                return $"<img src=\"data:image/png;base64,{base64}\" alt=\"equation\" />";
            }
        });
    }

    public static byte[] RenderMathMlToPng(string mathMl)
    {
        if (string.IsNullOrWhiteSpace(mathMl))
            return Array.Empty<byte>();

        var wirisEndpoint = ConfigurationManager.AppSettings["WirisMathTypeRenderUrl"];
        if (string.IsNullOrWhiteSpace(wirisEndpoint))
        {
            LogHandler.LogInfo("WirisMathTypeRenderUrl not configured. MathML equations will not be converted to images.");
            return Array.Empty<byte>();
        }

        try
        {
            ServicePointManager.SecurityProtocol =
                SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            var form = "mml=" + HttpUtility.UrlEncode(mathMl)
                       + "&format=png"
                       + "&fontFamily=" + HttpUtility.UrlEncode("Times New Roman")
                       + "&fontSize=" + HttpUtility.UrlEncode("12pt");
            var body = Encoding.UTF8.GetBytes(form);

            var request = (HttpWebRequest)WebRequest.Create(wirisEndpoint);
            request.Method = "POST";
            request.ContentType = "application/x-www-form-urlencoded";
            request.ContentLength = body.Length;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;

            using (var reqStream = request.GetRequestStream())
                reqStream.Write(body, 0, body.Length);

            using var response = (HttpWebResponse)request.GetResponse();
            using var respStream = response.GetResponseStream();
            if (respStream == null)
                return Array.Empty<byte>();

            using var ms = new MemoryStream();
            respStream.CopyTo(ms);
            var imageBytes = ms.ToArray();
            if (imageBytes.Length > 0)
            {
                LogHandler.LogInfo($"MathMlImageHelper: Wiris rendered PNG ({imageBytes.Length} bytes).");
                return imageBytes;
            }
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            LogHandler.LogInfo("MathMlImageHelper: HttpWebRequest failed; trying curl fallback.");
        }

        return RenderMathMlToPngViaCurl(wirisEndpoint, mathMl);
    }

    private static byte[] RenderMathMlToPngViaCurl(string wirisEndpoint, string mathMl)
    {
        try
        {
            var outFile = Path.Combine(Path.GetTempPath(), "wiris-" + Guid.NewGuid().ToString("N") + ".png");
            var args =
                $"-s -o \"{outFile}\" -X POST \"{wirisEndpoint}\" " +
                $"--data-urlencode \"mml={mathMl}\" " +
                "--data-urlencode \"format=png\" " +
                "--data-urlencode \"fontFamily=Times New Roman\" " +
                "--data-urlencode \"fontSize=12pt\"";

            var psi = new ProcessStartInfo
            {
                FileName = "curl.exe",
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            using (var process = Process.Start(psi))
            {
                if (process == null)
                    return Array.Empty<byte>();
                process.WaitForExit(30000);
            }

            if (!System.IO.File.Exists(outFile))
                return Array.Empty<byte>();

            var bytes = System.IO.File.ReadAllBytes(outFile);
            try { System.IO.File.Delete(outFile); } catch { /* ignore */ }

            if (bytes.Length > 0)
                LogHandler.LogInfo($"MathMlImageHelper: curl rendered PNG ({bytes.Length} bytes).");

            return bytes;
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            return Array.Empty<byte>();
        }
    }
}
