using System;
using Corno.Data.Common;

namespace Corno.Data.Corno.Certificates;

public class CertificatePayment : BaseModel
{
    public int CertificateId { get; set; }
    public string TransactionId { get; set; }
    public double? Amount { get; set; }
    public string PaymentStatus { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string CallbackSource { get; set; }
    public string EaseBuzzStatus { get; set; }
    public bool IsPrimaryPayment { get; set; }
    public string Remarks { get; set; }

    public virtual Certificate Certificate { get; set; }
}

public static class CertificatePaymentStatus
{
    public const string Success = "Success";
    public const string Failure = "Failure";
    public const string Duplicate = "Duplicate";
}
