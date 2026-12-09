using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Mvc;
using Corno.Data.Corno.Certificates;
using Corno.Data.Helpers;
using Corno.Data.Operation;
using Corno.Globals.Constants;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Certificates.Models;
using Corno.Services.Corno;
using Corno.Services.Corno.Interfaces;
using Corno.Services.Core.Interfaces;
using Corno.Services.Payment.Interfaces;

namespace Corno.Services.Certificates;

public class CertificateService : MainService<Certificate>, ICertificateService
{
    private readonly ICertificateFeeService _feeService;
    private readonly IEaseBuzzService _easeBuzzService;
    private readonly IGenericRepository<CertificateSubjectDetail> _detailRepository;
    private readonly IGenericRepository<CertificatePayment> _paymentRepository;

    public CertificateService(ICertificateFeeService feeService, IEaseBuzzService easeBuzzService)
    {
        _feeService = feeService;
        _easeBuzzService = easeBuzzService;
        _detailRepository = Bootstrapper.Bootstrapper.Get<IGenericRepository<CertificateSubjectDetail>>();
        _paymentRepository = Bootstrapper.Bootstrapper.Get<IGenericRepository<CertificatePayment>>();
    }

    public Certificate GetLatest(string prn, int certificateTypeId)
    {
        return GetQuery()
            .Where(c => c.PrnNo == prn && c.CertificateTypeId == certificateTypeId)
            .OrderByDescending(c => c.Id)
            .FirstOrDefault();
    }

    public Certificate GetByPrnInstance(string prn, int certificateTypeId, int? instanceId)
    {
        if (string.IsNullOrWhiteSpace(prn))
            return null;

        prn = prn.Trim();
        var query = GetQuery()
            .Where(c => c.PrnNo == prn && c.CertificateTypeId == certificateTypeId);

        query = instanceId.HasValue
            ? query.Where(c => c.InstanceId == instanceId.Value)
            : query.Where(c => c.InstanceId == null);

        return query.OrderByDescending(c => c.Id).FirstOrDefault();
    }

    public bool IsStudentCertificatePending(string prn, int certificateTypeId)
    {
        var latest = GetLatest(prn, certificateTypeId);
        return latest != null
               && latest.SmsSentStatus == "Y"
               && latest.SmsSentDate != null
               && latest.PaymentStatus != StatusConstants.Paid;
    }

    public void SaveCertificate(Certificate certificate, IEnumerable<CertificateSubjectDetail> details)
    {
        if (certificate == null)
            throw new Exception("Certificate is required.");

        certificate.PrnNo = certificate.PrnNo?.Trim();
        certificate.FeeAmount = ResolveFeeAmount(certificate.CertificateTypeId);

        if (!(certificate.Id > 0))
        {
            var duplicate = GetByPrnInstance(certificate.PrnNo, certificate.CertificateTypeId, certificate.InstanceId);
            if (duplicate != null)
                certificate.Id = duplicate.Id;
        }

        if (certificate.Id > 0)
        {
            var existing = GetById(certificate.Id);
            if (existing == null)
                throw new Exception("Certificate not found.");

            if (existing.IsPaid)
                throw new Exception("Certificate is already paid. Duplicate save is not allowed.");

            existing.UpdateUserData();
            CopyCertificateFields(existing, certificate);
            existing.PaymentStatus = string.IsNullOrWhiteSpace(existing.PaymentStatus)
                ? StatusConstants.InProcess
                : existing.PaymentStatus;

            var existingDetails = _detailRepository.GetQuery()
                .Where(d => d.CertificateId == existing.Id).ToList();
            foreach (var detail in existingDetails)
                _detailRepository.Delete(detail);

            if (details != null)
            {
                foreach (var detail in details)
                {
                    detail.CertificateId = existing.Id ?? 0;
                    detail.Reset();
                    _detailRepository.Add(detail);
                }
            }

            Update(existing);
            certificate.Id = existing.Id;
            certificate.PaymentStatus = existing.PaymentStatus;
        }
        else
        {
            certificate.PaymentStatus = StatusConstants.InProcess;
            Add(certificate);
            Save();

            if (details != null)
            {
                foreach (var detail in details)
                {
                    detail.CertificateId = certificate.Id ?? 0;
                    detail.Reset();
                    _detailRepository.Add(detail);
                }
            }
        }

        Save();
        _detailRepository.Save();
    }

    public void MarkLinkSent(int certificateId, string smsResponse)
    {
        var certificate = GetById(certificateId);
        if (certificate == null)
            throw new Exception("Certificate not found.");

        certificate.SmsSentStatus = "Y";
        certificate.SmsSentDate = DateTime.Now;
        certificate.SmsResponse = smsResponse;
        certificate.UpdateUserData();
        Update(certificate);
        Save();
    }

    public string CreatePaymentLink(Certificate certificate, string successUrl, string failureUrl, string productInfo)
    {
        if (certificate.IsPaid)
            throw new Exception("Certificate fee is already paid.");

        certificate.TransactionId = DateTime.Now.ToString("ddMMyyhhmmssfff");
        certificate.UpdateUserData();

        var student = Bootstrapper.Bootstrapper.Get<ICertificateLookupService>().GetStudentByPrn(certificate.PrnNo);

        var operationRequest = new OperationRequest
        {
            InputData = new Dictionary<string, object>
            {
                [ModelConstants.FormType] = $"Certificate{certificate.CertificateTypeId}",
                [ModelConstants.TransactionId] = certificate.TransactionId,
                [ModelConstants.StudentName] = student?.StudentName ?? certificate.PrnNo,
                [ModelConstants.Email] = student?.StudentEmail ?? "exam.ps@bharatividyapeeth.edu",
                [ModelConstants.Mobile] = student?.StudentMobile,
                [ModelConstants.Amount] = (certificate.FeeAmount ?? 0).ToString(CultureInfo.InvariantCulture),
                [ModelConstants.ProductInfo] = productInfo,
                [ModelConstants.SuccessUrl] = successUrl,
                [ModelConstants.FailureUrl] = failureUrl,
                [ModelConstants.PaymentMode] = string.Empty,
                [ModelConstants.SplitPayments] = string.Empty,
                [ModelConstants.PrnNo] = certificate.PrnNo,
                [ModelConstants.CollegeId] = (certificate.CollegeId ?? 0).ToString(),
                [ModelConstants.CourseId] = (certificate.CourseId ?? 0).ToString(),
                [ModelConstants.InstanceId] = (certificate.InstanceId ?? 0).ToString(),
                ["Udf6"] = (certificate.Id ?? 0).ToString()
            }
        };

        var paymentUrl = _easeBuzzService.GetPaymentLinkUrl(operationRequest);
        certificate.PaymentUrl = paymentUrl;
        certificate.PaymentLinkCreatedDate = DateTime.Now;
        Update(certificate);
        Save();

        return paymentUrl;
    }

    public void RecordPaymentAttempt(FormCollection form, string callbackSource, IEaseBuzzService easeBuzzService)
    {
        easeBuzzService.PaymentApiResponse(form);

        var transactionId = form[EaseBuzzConstants.TransactionId];
        var certificateId = form[EaseBuzzConstants.Udf6].ToInt();
        var status = form[EaseBuzzConstants.Status] ?? form["status"];
        var amount = form[EaseBuzzConstants.Amount].ToDouble();
        var paymentDate = DateTime.Now;

        if (certificateId <= 0)
        {
            var prn = form[EaseBuzzConstants.Udf1];
            var typeText = form[EaseBuzzConstants.Udf5]?.Replace("Certificate", string.Empty);
            if (int.TryParse(typeText, out var typeId))
                certificateId = GetLatest(prn, typeId)?.Id ?? 0;
        }

        if (certificateId <= 0)
            throw new Exception("Invalid certificate reference in payment callback.");

        var certificate = GetById(certificateId);
        if (certificate == null)
            throw new Exception("Certificate not found for payment callback.");

        if (!string.IsNullOrEmpty(transactionId))
        {
            var existingAttempt = _paymentRepository.GetQuery()
                .FirstOrDefault(p => p.TransactionId == transactionId
                                     && p.PaymentStatus == CertificatePaymentStatus.Success
                                     && p.CallbackSource == callbackSource);
            if (existingAttempt != null)
                return;
        }

        var paymentLog = new CertificatePayment
        {
            CertificateId = certificateId,
            TransactionId = transactionId,
            Amount = amount,
            PaymentDate = paymentDate,
            CallbackSource = callbackSource,
            EaseBuzzStatus = status,
            IsPrimaryPayment = false
        };

        if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
        {
            paymentLog.PaymentStatus = CertificatePaymentStatus.Failure;
            paymentLog.Remarks = "Payment failed at gateway.";
            _paymentRepository.Add(paymentLog);
            _paymentRepository.Save();
            return;
        }

        if (certificate.PaymentStatus == StatusConstants.Paid)
        {
            paymentLog.PaymentStatus = CertificatePaymentStatus.Duplicate;
            paymentLog.Remarks = "Duplicate payment — certificate already paid.";
            _paymentRepository.Add(paymentLog);
            _paymentRepository.Save();
            return;
        }

        certificate.PaymentStatus = StatusConstants.Paid;
        certificate.PaidAmount = amount;
        certificate.PaymentDate = paymentDate;
        certificate.TransactionId = transactionId;
        certificate.UpdateUserData();
        Update(certificate);

        paymentLog.PaymentStatus = CertificatePaymentStatus.Success;
        paymentLog.IsPrimaryPayment = true;
        paymentLog.Remarks = "Primary payment recorded.";
        _paymentRepository.Add(paymentLog);

        Save();
        _paymentRepository.Save();

        if (certificate.CertificateTypeId == 7)
        {
            try
            {
                Bootstrapper.Bootstrapper.Get<ICertificateDebarredService>().MarkPaymentSuccess(certificate);
            }
            catch
            {
                // Payment already recorded in OnlineExam; DEBARRED sync failure should not roll back payment.
            }
        }
    }

    public double ResolveFeeAmount(int formType)
    {
        var fee = _feeService.GetFee(formType);
        if (fee == null)
            throw new Exception("Certificate fee not configured for this form type.");
        return fee.Fee;
    }

    public IList<CertificateSubjectDetail> GetSubjectDetails(int certificateId)
    {
        return _detailRepository.GetQuery()
            .Where(d => d.CertificateId == certificateId)
            .OrderBy(d => d.SerialNo)
            .ToList();
    }

    public IList<MalpracticeExcelRowDto> GetMalpracticeExcelRows(int instanceId, int collegeId)
    {
        var certificates = GetQuery()
            .Where(c => c.CertificateTypeId == 7
                        && c.InstanceId == instanceId
                        && c.CollegeId == collegeId)
            .OrderBy(c => c.Id)
            .ToList();
        if (certificates.Count == 0)
            return new List<MalpracticeExcelRowDto>();

        var certificateIds = certificates.Select(c => c.Id).ToList();
        var details = _detailRepository.GetQuery()
            .Where(d => certificateIds.Contains(d.CertificateId) && d.IsSelected != false)
            .OrderBy(d => d.CertificateId)
            .ThenBy(d => d.SerialNo)
            .ToList();
        if (details.Count == 0)
            return new List<MalpracticeExcelRowDto>();

        var core = Bootstrapper.Bootstrapper.Get<ICoreService>();
        var instance = core.Tbl_SYS_INST_Repository
            .FirstOrDefault(i => i.Num_PK_INST_SRNO == instanceId, i => i);
        var sessionName = instance?.Var_INST_REM;

        var college = core.TBL_COLLEGE_MSTRRepository
            .FirstOrDefault(c => c.Num_PK_COLLEGE_CD == collegeId, c => c);
        var collegeName = college?.Var_CL_COLLEGE_NM1;

        var facultyIds = certificates
            .Where(c => c.FacultyId.HasValue && c.FacultyId.Value > 0 && c.FacultyId.Value <= short.MaxValue)
            .Select(c => (short)c.FacultyId.Value)
            .Distinct()
            .ToList();
        var faculties = facultyIds.Count == 0
            ? new Dictionary<int, string>()
            : core.Tbl_FACULTY_MSTR_Repository
                .Get(f => facultyIds.Contains(f.Num_PK_FA_CD))
                .ToList()
                .GroupBy(f => (int)f.Num_PK_FA_CD)
                .ToDictionary(g => g.Key, g => g.First().Var_FA_NM);

        var courseIds = certificates
            .Where(c => c.CourseId.HasValue && c.CourseId.Value > 0 && c.CourseId.Value <= short.MaxValue)
            .Select(c => (short)c.CourseId.Value)
            .Distinct()
            .ToList();
        var courses = courseIds.Count == 0
            ? new Dictionary<int, string>()
            : core.Tbl_COURSE_MSTR_Repository
                .Get(c => courseIds.Contains(c.Num_PK_CO_CD))
                .ToList()
                .GroupBy(c => (int)c.Num_PK_CO_CD)
                .ToDictionary(g => g.Key, g => g.First().Var_CO_NM);

        var partIds = details
            .Where(d => d.CoursePartId.HasValue && d.CoursePartId.Value > 0 && d.CoursePartId.Value <= short.MaxValue)
            .Select(d => (short)d.CoursePartId.Value)
            .Distinct()
            .ToList();
        var parts = partIds.Count == 0
            ? new Dictionary<int, string>()
            : core.Tbl_COURSE_PART_MSTR_Repository
                .Get(p => partIds.Contains(p.Num_PK_COPRT_NO))
                .ToList()
                .GroupBy(p => (int)p.Num_PK_COPRT_NO)
                .ToDictionary(g => g.Key, g => g.First().Var_COPRT_DESC);

        var subjectIds = details
            .Where(d => d.SubjectId.HasValue && d.SubjectId.Value > 0)
            .Select(d => d.SubjectId.Value)
            .Distinct()
            .ToList();
        var subjects = subjectIds.Count == 0
            ? new List<Data.Core.Tbl_SUBJECT_MSTR>()
            : core.Tbl_SUBJECT_MSTR_Repository
                .Get(s => subjectIds.Contains(s.Num_PK_SUB_CD))
                .ToList();

        var prns = certificates
            .Select(c => c.PrnNo)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .Distinct()
            .ToList();
        var students = prns.Count == 0
            ? new List<Data.Core.Tbl_STUDENT_INFO>()
            : core.Tbl_STUDENT_INFO_Repository
                .Get(s => prns.Contains(s.Chr_PK_PRN_NO))
                .ToList();
        var studentByPrn = students
            .GroupBy(s => s.Chr_PK_PRN_NO)
            .ToDictionary(g => g.Key, g => g.First());

        var addresses = prns.Count == 0
            ? new List<Data.Core.Tbl_STUDENT_INFO_ADR>()
            : core.Tbl_STUDENT_INFO_ADR_Repository
                .Get(a => prns.Contains(a.Chr_FK_PRN_NO))
                .ToList();
        var addressByPrn = addresses
            .GroupBy(a => a.Chr_FK_PRN_NO)
            .ToDictionary(g => g.Key, g => g.First());

        short instanceShort = instanceId > short.MaxValue ? (short)0 : (short)instanceId;
        var yrChanges = prns.Count == 0
            ? new List<Data.Core.Tbl_STUDENT_YR_CHNG>()
            : core.Tbl_STUDENT_YR_CHNG_Repository
                .Get(y => prns.Contains(y.Chr_FK_PRN_NO) && y.Num_FK_INST_NO == instanceShort)
                .ToList();
        var seatByPrn = yrChanges
            .GroupBy(y => y.Chr_FK_PRN_NO)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(y => y.Dtm_DTE_CR).ThenByDescending(y => y.Num_ST_SEAT_NO).First().Num_ST_SEAT_NO);

        var debars = core.Tbl_STUDENT_DEBARRED_Repository
            .Get(d => certificateIds.Contains(d.CertificateId ?? 0))
            .ToList();
        var debarByCertificateId = debars
            .Where(d => d.CertificateId.HasValue)
            .GroupBy(d => d.CertificateId.Value)
            .ToDictionary(g => g.Key, g => g.First().Id);

        var certificateById = certificates.ToDictionary(c => c.Id);
        var rows = new List<MalpracticeExcelRowDto>();
        var serialNo = 1;
        foreach (var detail in details)
        {
            if (!certificateById.TryGetValue(detail.CertificateId, out var certificate))
                continue;

            var prn = certificate.PrnNo?.Trim();
            studentByPrn.TryGetValue(prn ?? string.Empty, out var student);
            addressByPrn.TryGetValue(prn ?? string.Empty, out var address);

            string facultyName = null;
            if (certificate.FacultyId.HasValue)
                faculties.TryGetValue(certificate.FacultyId.Value, out facultyName);

            string programmeName = null;
            if (certificate.CourseId.HasValue)
                courses.TryGetValue(certificate.CourseId.Value, out programmeName);

            string partName = null;
            if (detail.CoursePartId.HasValue)
                parts.TryGetValue(detail.CoursePartId.Value, out partName);

            string subjectName = null;
            if (detail.SubjectId.HasValue)
            {
                var subject = subjects.FirstOrDefault(s =>
                    s.Num_PK_SUB_CD == detail.SubjectId.Value
                    && (!detail.CoursePartId.HasValue
                        || s.Num_FK_COPRT_NO == detail.CoursePartId.Value));
                subject ??= subjects.FirstOrDefault(s => s.Num_PK_SUB_CD == detail.SubjectId.Value);
                subjectName = subject?.Var_SUBJECT_NM;
            }

            string seatNo = null;
            if (!string.IsNullOrWhiteSpace(prn) && seatByPrn.TryGetValue(prn, out var seat) && seat.HasValue)
                seatNo = seat.Value.ToString(CultureInfo.InvariantCulture);

            int? debarId = null;
            if (certificate.Id.HasValue
                && debarByCertificateId.TryGetValue(certificate.Id.Value, out var debar))
                debarId = debar;

            rows.Add(new MalpracticeExcelRowDto
            {
                SerialNo = serialNo++,
                FacultyId = certificate.FacultyId,
                FacultyName = facultyName,
                CollegeId = certificate.CollegeId,
                CollegeName = collegeName,
                Prn = prn,
                SeatNo = seatNo,
                StudentName = student?.Var_ST_NM,
                ProgrammeId = certificate.CourseId,
                ProgrammeName = programmeName,
                PartId = detail.CoursePartId,
                PartName = partName,
                SubjectId = detail.SubjectId,
                SubjectName = subjectName,
                NatureOfUnfairmeans = detail.CopyAttempted,
                Description = detail.Description,
                Instance = certificate.InstanceId,
                Session = sessionName,
                DebarId = debarId,
                Gender = FormatGender(student?.Chr_ST_SEX_CD),
                Mail = address?.Chr_Student_Email,
                Mobile = address?.Num_MOBILE,
                MeetingDate = certificate.MeetingDate,
                MeetingMode = certificate.MeetingType
            });
        }

        return rows;
    }

    private static string FormatGender(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        switch (code.Trim().ToUpperInvariant())
        {
            case "M":
            case "MALE":
                return "Male";
            case "F":
            case "FEMALE":
                return "Female";
            default:
                return code.Trim();
        }
    }

    private static void CopyCertificateFields(Certificate target, Certificate source)
    {
        target.CertificateTypeId = source.CertificateTypeId;
        target.OutwardNo = source.OutwardNo;
        target.InstanceId = source.InstanceId;
        target.PrnNo = source.PrnNo;
        target.CollegeId = source.CollegeId;
        target.CentreId = source.CentreId;
        target.CourseId = source.CourseId;
        target.BranchId = source.BranchId;
        target.FacultyId = source.FacultyId;
        target.YearOfPassing = source.YearOfPassing;
        target.PassingSession = source.PassingSession;
        target.ProgrammeDuration = source.ProgrammeDuration;
        target.ModeOfStudy = source.ModeOfStudy;
        target.GradeClass = source.GradeClass;
        target.Cgpa = source.Cgpa;
        target.ProportionalPercentage = source.ProportionalPercentage;
        target.Remark = source.Remark;
        target.ReceiverName = source.ReceiverName;
        target.Designation = source.Designation;
        target.CompanyName = source.CompanyName;
        target.Address1 = source.Address1;
        target.City = source.City;
        target.PinCode = source.PinCode;
        target.LetterReferenceNo = source.LetterReferenceNo;
        target.AwardOfDegree = source.AwardOfDegree;
        target.CheckedAndVerifiedBy = source.CheckedAndVerifiedBy;
        target.MeetingDate = source.MeetingDate;
        target.Punishment = source.Punishment;
        target.MeetingType = source.MeetingType;
        target.FeeAmount = source.FeeAmount;
    }
}
