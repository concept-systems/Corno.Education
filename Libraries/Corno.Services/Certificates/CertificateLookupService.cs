using System;
using System.Collections.Generic;
using System.Linq;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Certificates.Models;
using Corno.Services.Core.Interfaces;

namespace Corno.Services.Certificates;

public class CertificateLookupService : ICertificateLookupService
{
    private readonly ICoreService _coreService;

    public CertificateLookupService(ICoreService coreService)
    {
        _coreService = coreService;
    }

    public string ResolvePrn(string prnOrSeatNo)
    {
        var key = prnOrSeatNo?.Trim();
        if (string.IsNullOrWhiteSpace(key))
            throw new Exception("Enter PRN or Seat No.");

        var byPrn = _coreService.Tbl_STUDENT_COURSE_Repository
            .FirstOrDefault(s => s.Chr_FK_PRN_NO == key, p => p);
        if (byPrn != null)
            return key;

        if (!long.TryParse(key, out var seatNo) || seatNo <= 0)
            throw new Exception($"PRN '{key}' not found.");

        var yrChange = _coreService.Tbl_STUDENT_YR_CHNG_Repository
            .Get(y => y.Num_ST_SEAT_NO == seatNo)
            .OrderByDescending(y => y.Dtm_DTE_CR)
            .ThenByDescending(y => y.Num_FK_INST_NO)
            .FirstOrDefault();

        if (yrChange == null || string.IsNullOrWhiteSpace(yrChange.Chr_FK_PRN_NO))
            throw new Exception($"No student found for PRN/Seat No '{key}'.");

        return yrChange.Chr_FK_PRN_NO.Trim();
    }

    public CertificateStudentDto GetStudentByPrn(string prn)
    {
        prn = ResolvePrn(prn);

        var studentCourse = _coreService.Tbl_STUDENT_COURSE_Repository
            .FirstOrDefault(s => s.Chr_FK_PRN_NO == prn, p => p);
        if (studentCourse == null)
            throw new Exception($"PRN '{prn}' not found.");

        var studentInfo = _coreService.Tbl_STUDENT_INFO_Repository
            .FirstOrDefault(s => s.Chr_PK_PRN_NO == prn, p => p);
        var studentAdr = _coreService.Tbl_STUDENT_INFO_ADR_Repository
            .FirstOrDefault(s => s.Chr_FK_PRN_NO == prn, p => p);

        var college = _coreService.TBL_COLLEGE_MSTRRepository
            .FirstOrDefault(c => c.Num_PK_COLLEGE_CD == studentCourse.Num_ST_COLLEGE_CD, p => p);
        var course = _coreService.Tbl_COURSE_MSTR_Repository
            .FirstOrDefault(c => c.Num_PK_CO_CD == studentCourse.Num_FK_CO_CD, p => p);
        var branch = _coreService.Tbl_BRANCH_MSTR_Repository
            .FirstOrDefault(b => b.Num_PK_BR_CD == studentCourse.Num_FK_BR_CD, p => p);

        // Semester = latest course part from YRChange (fall back to student course).
        var latestYrChange = _coreService.Tbl_STUDENT_YR_CHNG_Repository
            .Get(y => y.Chr_FK_PRN_NO == prn)
            .OrderByDescending(y => y.Dtm_DTE_CR)
            .ThenByDescending(y => y.Num_FK_INST_NO)
            .FirstOrDefault();
        var coursePartNo = latestYrChange?.Num_FK_COPRT_NO ?? studentCourse.Num_FK_COPRT_NO;

        var coursePart = _coreService.Tbl_COURSE_PART_MSTR_Repository
            .FirstOrDefault(c => c.Num_PK_COPRT_NO == coursePartNo, p => p);

        var cgpa = GetCgpa(prn);

        return new CertificateStudentDto
        {
            PrnNo = prn,
            StudentName = studentInfo?.Var_ST_NM,
            Gender = FormatGender(studentInfo?.Chr_ST_SEX_CD),
            CollegeId = college?.Num_PK_COLLEGE_CD,
            CollegeName = college != null ? $"({college.Num_PK_COLLEGE_CD}) {college.Var_CL_COLLEGE_NM1}" : string.Empty,
            CentreId = studentCourse.Num_FK_DistCenter_ID,
            CourseId = course?.Num_PK_CO_CD,
            CourseName = course != null ? $"({course.Num_PK_CO_CD}) {course.Var_CO_NM}" : string.Empty,
            BranchId = branch?.Num_PK_BR_CD,
            BranchName = branch != null ? $"({branch.Num_PK_BR_CD}) {branch.Var_BR_NM}" : string.Empty,
            FacultyId = course?.Num_FK_FA_CD,
            StudentMobile = studentAdr?.Num_MOBILE,
            StudentEmail = studentAdr?.Chr_Student_Email,
            Photo = ToPhotoDataUrl(studentAdr?.Ima_ST_PHOTO),
            CoursePartName = coursePart != null
                ? $"({coursePart.Num_PK_COPRT_NO}) {coursePart.Var_COPRT_DESC}"
                : null,
            AdmissionYear = studentCourse.Chr_ST_REG_YEAR,
            Cgpa = cgpa,
            ProportionalPercentage = cgpa.HasValue ? (cgpa.Value - 0.5) * 10 : null
        };
    }

    public IList<BacklogSubjectRowDto> GetBacklogSubjects(string prn)
    {
        var rows = _coreService.Tbl_STUDENT_SUBJECT_Repository
            .Get(s => s.Chr_FK_PRN_NO == prn
                      && (s.Chr_ST_SUB_RES == "F" || s.Chr_ST_SUB_RES == "N"), s => s)
            .ToList();

        var serialNo = 1;
        return rows.Select(r =>
        {
            var subject = _coreService.Tbl_SUBJECT_MSTR_Repository
                .FirstOrDefault(s => s.Num_PK_SUB_CD == r.Num_FK_SUB_CD
                                     && s.Num_FK_COPRT_NO == r.Num_FK_COPRT_NO, p => p);
            var coursePart = _coreService.Tbl_COURSE_PART_MSTR_Repository
                .FirstOrDefault(c => c.Num_PK_COPRT_NO == r.Num_FK_COPRT_NO, p => p);
            return new BacklogSubjectRowDto
            {
                SerialNo = serialNo++,
                CoursePartId = r.Num_FK_COPRT_NO,
                CoursePartName = coursePart?.Var_COPRT_DESC,
                SubjectId = r.Num_FK_SUB_CD,
                SubjectCode = ResolveSubjectCode(subject, r.Num_FK_SUB_CD),
                SubjectName = subject?.Var_SUBJECT_NM,
                MarksObtained = r.Num_ST_SUB_MRK?.ToString(),
                Remark = r.Chr_ST_SUB_RES,
                IsSelected = true
            };
        }).ToList();
    }

    public IList<SemesterSgpaRowDto> GetConversionSemesters(string prn)
    {
        var rows = _coreService.TBL_STUDENT_CGPA_Repository
            .Get(c => c.Chr_FK_PRN_NO == prn && c.Chr_CGPA_RES == "P", c => c)
            .OrderBy(c => c.Num_FK_COPRT_NO)
            .ToList();

        var serialNo = 1;
        return rows.Select(r =>
        {
            var coursePart = _coreService.Tbl_COURSE_PART_MSTR_Repository
                .FirstOrDefault(c => c.Num_PK_COPRT_NO == r.Num_FK_COPRT_NO, p => p);
            return new SemesterSgpaRowDto
            {
                SerialNo = serialNo++,
                CoursePartId = r.Num_FK_COPRT_NO,
                CoursePartName = coursePart?.Var_COPRT_DESC,
                Sgpa = r.Num_CGPA.HasValue ? (double?)r.Num_CGPA.Value : null,
                ProportionalPercent = r.Num_CGPA.HasValue ? ((double)r.Num_CGPA.Value - 0.5) * 10 : null,
                IsSelected = true
            };
        }).ToList();
    }

    public double? GetCgpa(string prn)
    {
        var row = _coreService.TBL_STUDENT_CGPA_Repository
            .Get(c => c.Chr_FK_PRN_NO == prn, c => c)
            .OrderByDescending(c => c.Num_FK_INST_NO)
            .ThenByDescending(c => c.Num_FK_COPRT_NO)
            .FirstOrDefault();
        return row?.Num_CGPA.HasValue == true ? (double?)row.Num_CGPA.Value : null;
    }

    public IList<MalpracticeSubjectRowDto> GetMalpracticeSubjects(string prn, int instanceId)
    {
        var rows = _coreService.Tbl_STUDENT_SUBJECT_Repository
            .Get(s => s.Chr_FK_PRN_NO == prn && s.Num_FK_INST_NO == instanceId, s => s)
            .ToList();

        // Session instance may not have subject rows yet; fall back to latest instance for this PRN.
        if (rows.Count == 0)
        {
            var latestInstance = _coreService.Tbl_STUDENT_SUBJECT_Repository
                .Get(s => s.Chr_FK_PRN_NO == prn, s => s)
                .Select(s => (int?)s.Num_FK_INST_NO)
                .OrderByDescending(i => i)
                .FirstOrDefault();

            if (latestInstance.HasValue && latestInstance.Value != instanceId)
            {
                rows = _coreService.Tbl_STUDENT_SUBJECT_Repository
                    .Get(s => s.Chr_FK_PRN_NO == prn && s.Num_FK_INST_NO == latestInstance.Value, s => s)
                    .ToList();
            }
        }

        var serialNo = 1;
        return rows.Select(r =>
        {
            var subject = _coreService.Tbl_SUBJECT_MSTR_Repository
                .FirstOrDefault(s => s.Num_PK_SUB_CD == r.Num_FK_SUB_CD
                                     && s.Num_FK_COPRT_NO == r.Num_FK_COPRT_NO, p => p);
            var coursePart = _coreService.Tbl_COURSE_PART_MSTR_Repository
                .FirstOrDefault(c => c.Num_PK_COPRT_NO == r.Num_FK_COPRT_NO, p => p);
            return new MalpracticeSubjectRowDto
            {
                SerialNo = serialNo++,
                CoursePartId = r.Num_FK_COPRT_NO,
                CoursePartName = coursePart?.Var_COPRT_DESC,
                SubjectId = r.Num_FK_SUB_CD,
                SubjectCode = ResolveSubjectCode(subject, r.Num_FK_SUB_CD),
                SubjectName = subject?.Var_SUBJECT_NM,
                IsSelected = false
            };
        }).ToList();
    }

    private static string ResolveSubjectCode(Data.Core.Tbl_SUBJECT_MSTR subject, int subjectId)
    {
        if (subject != null && !string.IsNullOrWhiteSpace(subject.Var_SUBJECT_SHRT_NM))
            return subject.Var_SUBJECT_SHRT_NM.Trim();
        return subjectId.ToString();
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

    private static string ToPhotoDataUrl(byte[] photoBytes)
    {
        if (photoBytes == null || photoBytes.Length == 0)
            return null;
        return "data:image;base64," + Convert.ToBase64String(photoBytes);
    }
}
