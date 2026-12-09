using System;
using System.Configuration;
using System.Linq;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.SMS.Interfaces;

namespace Corno.Services.Certificates;

public class CertificateSmsService : ICertificateSmsService
{
    private readonly ISmsService _smsService;
    private readonly string _smsUrl;

    public CertificateSmsService(ISmsService smsService)
    {
        _smsService = smsService;
        _smsUrl = ConfigurationManager.AppSettings["SmsUrl"];
    }

    public string SendCertificateLinkSms(string mobile, string prn, string certificateName, double amount, string paymentUrl)
    {
        mobile = NormalizeMobile(mobile);
        if (string.IsNullOrWhiteSpace(mobile))
            throw new Exception("Mobile number is required to send SMS.");
        if (string.IsNullOrWhiteSpace(paymentUrl))
            throw new Exception("Payment URL is required to send SMS.");

        // Prefer DLT-style template from Web.config (same pattern as ExamLinkSms).
        var template = ConfigurationManager.AppSettings["CertificateLinkSms"];
        string body;
        if (!string.IsNullOrWhiteSpace(template) && template.Contains("{#var#}"))
        {
            body = ReplaceVars(template, certificateName, prn, amount.ToString("F0"), paymentUrl);
        }
        else
        {
            body = CertificateSmsTemplateProvider.GetLinkTemplate()
                .Replace("{PRN}", prn)
                .Replace("{CertificateName}", certificateName)
                .Replace("{Amount}", amount.ToString("F0"))
                .Replace("{URL}", paymentUrl);
        }

        return Send(mobile, body);
    }

    public string SendCertificatePaymentSms(string mobile, string prn, string certificateName, string transactionId, double amount)
    {
        mobile = NormalizeMobile(mobile);
        if (string.IsNullOrWhiteSpace(mobile))
            return "Skipped: mobile missing";

        var template = ConfigurationManager.AppSettings["CertificatePaymentSms"];
        string body;
        if (!string.IsNullOrWhiteSpace(template) && template.Contains("{#var#}"))
        {
            body = ReplaceVars(template, certificateName, transactionId);
        }
        else
        {
            body = CertificateSmsTemplateProvider.GetPaymentTemplate()
                .Replace("{PRN}", prn)
                .Replace("{CertificateName}", certificateName)
                .Replace("{TransactionId}", transactionId)
                .Replace("{Amount}", amount.ToString("F0"));
        }

        return Send(mobile, body);
    }

    private string Send(string mobile, string body)
    {
        if (string.IsNullOrEmpty(_smsUrl))
            throw new Exception("SMS URL not configured.");

        // Match LinkService / Appointment SMS pattern (working in this project).
        body = (body ?? string.Empty).Replace("&", "and");
        var uri = _smsUrl
            .Replace("@mobileNo", mobile)
            .Replace("@message", body);

        var response = _smsService.SendSms(uri);
        if (string.IsNullOrWhiteSpace(response))
            throw new Exception("SMS gateway returned an empty response.");

        // smsjust success typically looks like: 5844281876-2026_09_04
        var normalized = response.Trim();
        if (normalized.StartsWith("400:", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("404:", StringComparison.OrdinalIgnoreCase)
            || normalized.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0
            || normalized.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0
            || normalized.Equals("0", StringComparison.OrdinalIgnoreCase))
            throw new Exception($"SMS gateway rejected the message: {normalized}");

        return normalized;
    }

    private static string ReplaceVars(string template, params string[] values)
    {
        var result = template;
        foreach (var value in values)
            result = ReplaceFirst(result, "{#var#}", value ?? string.Empty);
        return result;
    }

    private static string ReplaceFirst(string text, string search, string replace)
    {
        var index = text.IndexOf(search, StringComparison.Ordinal);
        if (index < 0)
            return text;
        return text.Substring(0, index) + replace + text.Substring(index + search.Length);
    }

    private static string NormalizeMobile(string mobile)
    {
        if (string.IsNullOrWhiteSpace(mobile))
            return null;

        var digits = new string(mobile.Where(char.IsDigit).ToArray());
        if (digits.Length >= 10)
            digits = digits.Substring(digits.Length - 10);
        return digits.Length == 10 ? digits : null;
    }
}

public static class CertificateSmsTemplateProvider
{
    private const string LinkTemplate =
        "Please pay fee for {CertificateName} certificate of PRN {PRN} Rs.{Amount} at the link {URL}. Bharati Vidyapeeth.";

    private const string PaymentTemplate =
        "Your {CertificateName} certificate fee has been successfully paid with transaction ID {TransactionId}, Bharati Vidyapeeth.";

    public static string GetLinkTemplate() => LinkTemplate;
    public static string GetPaymentTemplate() => PaymentTemplate;
}
