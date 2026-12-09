namespace Corno.Services.Certificates.Interfaces;

public interface ICertificateSmsService
{
    string SendCertificateLinkSms(string mobile, string prn, string certificateName, double amount, string paymentUrl);
    string SendCertificatePaymentSms(string mobile, string prn, string certificateName, string transactionId, double amount);
}
