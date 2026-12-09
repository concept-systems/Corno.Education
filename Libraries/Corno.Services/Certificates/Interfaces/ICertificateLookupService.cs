using System.Collections.Generic;
using Corno.Services.Certificates.Models;

namespace Corno.Services.Certificates.Interfaces;

public interface ICertificateLookupService
{
    /// <summary>Resolves a PRN or Seat No to the student PRN.</summary>
    string ResolvePrn(string prnOrSeatNo);
    CertificateStudentDto GetStudentByPrn(string prn);
    IList<BacklogSubjectRowDto> GetBacklogSubjects(string prn);
    IList<SemesterSgpaRowDto> GetConversionSemesters(string prn);
    double? GetCgpa(string prn);
    IList<MalpracticeSubjectRowDto> GetMalpracticeSubjects(string prn, int instanceId);
}
