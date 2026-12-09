using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Web.Mvc;
using Corno.Data.Core;
using Corno.Data.Corno;
using Corno.Data.Helpers;
using Corno.Education.Controllers;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Core.Interfaces;
using Corno.Services.Helper;
using CsvHelper;
using CsvHelper.Configuration;
using Ganss.Excel;

namespace Corno.Education.Areas.Transactions.Controllers;

[Authorize]
public class AbcController : BaseController
{
    #region -- Constructors --
    public AbcController(ICoreService coreService)
    {
        _coreService = coreService;
    }
    #endregion

    #region -- Data Members --
    private readonly ICoreService _coreService;

    private static readonly int[] TheoryCategoryIds = ExamServerHelper.GetTheoryCategories();
    private static readonly int[] PracticalCategoryIds = ExamServerHelper.GetPracticalCategories();
    private static readonly int[] CeCategoryIds = [1, 5, 11, 22, 29, 45, 49, 50];

    private static readonly string[] StatementOfMarksFixedHeaders =
    [
        "ORG_NAME",
        "ACADEMIC_COURSE_ID",
        "COURSE_NAME",
        "BATCH",
        "STREAM",
        "STREAM_L",
        "SESSION",
        "REGN_NO",
        "RROLL",
        "CNAME",
        "GENDER",
        "DOB",
        "FNAME",
        "MNAME",
        "PHOTO",
        "MRKS_REC_STATUS",
        "RESULT",
        "YEAR",
        "MONTH",
        "DIVISION",
        "GRADE",
        "PERCENT",
        "DOI",
        "SEM",
        "EXAM_TYPE",
        "TOT",
        "TOT_MRKS",
        "GRAND_TOT_MAX",
        "GRAND_TOT_MRKS",
        "REMARKS",
        "ABC_ACCOUNT_ID",
        "ADMISSION_YEAR",
        "NCRF_LEVEL",
        "EXAM_CENTRE",
        "TERM_TYPE"
    ];
    #endregion

    #region -- Methods --
    private static string GetClassCode(Tbl_CLASS_MSTR studentClass, string yearlyResultFlag, Tbl_COURSE_PART_MSTR coursePart)
    {
        if (null != studentClass)
            return studentClass.Var_CLS_NM;
        var resultFlag = string.Empty;
        if (coursePart?.Chr_YEARLY_RES_FLG == "Y")
            resultFlag = yearlyResultFlag;
        var result = "-";
        switch (resultFlag)
        {
            case "F": result = "Fail"; break;
            case "T": result = "ATKT"; break;
            case "P": result = "Pass"; break;
            case "N": result = "Absent"; break;
            case "O": result = "Lower Exam Fail"; break;
        }

        return result;
    }

    private static StudentSubjectInfo ToStudentSubjectInfo(
        TBL_STUDENT_EXAMS exam,
        Tbl_STUDENT_SUBJECT subject,
        Tbl_GRADE_MSTR grade,
        short sourceInstanceId)
    {
        return new StudentSubjectInfo
        {
            Num_FK_INST_NO = exam.Num_FK_INST_NO,
            SourceInstanceId = sourceInstanceId,
            Chr_FK_PRN_NO = exam.Chr_FK_PRN_NO,
            Num_ST_SEAT_NO = exam.Num_ST_SEAT_NO,
            Num_FK_CO_CD = exam.Num_FK_CO_CD,
            Num_FK_COPRT_NO = exam.Num_FK_COPRT_NO,
            Num_FK_BR_CD = exam.Num_FK_BR_CD,
            Num_FK_CLASS_CD = exam.Num_FK_CLASS_CD,
            Chr_ST_YR_RES = exam.Chr_ST_YR_RES,
            Num_COPRT_SEMI_NO = exam.Num_COPRT_SEMI_NO,
            Num_FK_SUB_CD = subject.Num_FK_SUB_CD,
            Chr_ST_SUB_RES = subject.Chr_ST_SUB_RES,
            Num_ST_SUB_MRK = subject.Num_ST_SUB_MRK,
            Num_PK_GRD_CD = grade?.Num_PK_GRD_CD,
            Var_GRD_NM = grade?.Var_GRD_NM,
            Num_GRD_POINTS = grade?.Num_GRD_POINTS
        };
    }

    private AbcExportContext LoadExportContext(AbcViewModel viewModel, int instanceId)
    {
        var timeTableFreeze = _coreService.Tbl_TimeTableINST_Repository.Get(t =>
                t.Num_FK_INST_NO == instanceId && t.Num_PK_CO_CD == viewModel.CourseId)
            .FirstOrDefault();
        if (timeTableFreeze is { Chr_FreezeConvocation: "Y" })
            throw new Exception("Convocation is frozen. Not allowed to download data.");

        var instance = _coreService.Tbl_SYS_INST_Repository.Get(i => i.Num_PK_INST_SRNO == instanceId)
            .FirstOrDefault();
        var college = _coreService.TBL_COLLEGE_MSTRRepository.Get(c => c.Num_PK_COLLEGE_CD == viewModel.CollegeId).FirstOrDefault();
        var course = _coreService.Tbl_COURSE_MSTR_Repository.Get(c => c.Num_PK_CO_CD == viewModel.CourseId).FirstOrDefault();
        var coursePart = _coreService.Tbl_COURSE_PART_MSTR_Repository.Get(c => c.Num_PK_COPRT_NO == viewModel.CoursePartId).FirstOrDefault();
        var schedule = _coreService.Tbl_EXAM_SCHEDULE_MSTR_Repository.Get(c =>
            c.Num_FK_INST_NO == instanceId && c.Num_FK_COPRT_NO == viewModel.CoursePartId).FirstOrDefault();

        var selectedExams = _coreService.TBL_STUDENT_EXAMS_Repository.Get(e =>
            e.Num_FK_INST_NO == instanceId && (e.Num_FK_CO_CD ?? 0) == (viewModel.CourseId ?? 0) &&
            e.Num_FK_COPRT_NO == viewModel.CoursePartId).ToList();

        var yearChangePrns = _coreService.Tbl_STUDENT_YR_CHNG_Repository.Get(y =>
                y.Num_FK_INST_NO == instanceId && y.Num_FK_COL_CD == viewModel.CollegeId)
            .Select(y => y.Chr_FK_PRN_NO)
            .Distinct()
            .ToList();

        var eligibleExams = selectedExams
            .Where(e => yearChangePrns.Contains(e.Chr_FK_PRN_NO))
            .ToList();
        var eligiblePrns = eligibleExams.Select(e => e.Chr_FK_PRN_NO).Distinct().ToList();

        if (eligiblePrns.Count == 0)
        {
            return new AbcExportContext
            {
                InstanceId = instanceId,
                SelectedCoursePartId = (short)(viewModel.CoursePartId ?? 0),
                Instance = instance,
                College = college,
                Course = course,
                CoursePart = coursePart,
                Schedule = schedule,
                EligibleExams = [],
                ExamSubjects = [],
                StudentInfos = [],
                StudentInfoAdrs = [],
                StudentCourses = [],
                Branches = [],
                Classes = [],
                CgpaList = [],
                Subjects = [],
                SubjectCategories = [],
                StudentCatMarks = [],
                ExamCentreName = string.Empty
            };
        }

        var currentSubjects = _coreService.Tbl_STUDENT_SUBJECT_Repository.Get(s =>
            s.Num_FK_INST_NO == instanceId &&
            s.Num_FK_COPRT_NO == viewModel.CoursePartId &&
            eligiblePrns.Contains(s.Chr_FK_PRN_NO) &&
            s.Chr_ST_SUB_CAN != "Y").ToList();

        var grades = _coreService.Tbl_GRADE_MSTR_Repository.Get().ToList();

        var examSubjects = new List<StudentSubjectInfo>();
        foreach (var exam in eligibleExams)
        {
            var subjectsForExam = currentSubjects
                .Where(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO)
                .ToList();

            foreach (var subject in subjectsForExam)
            {
                var grade = grades.FirstOrDefault(g =>
                    g.Num_FK_CO_CD == (exam.Num_FK_CO_CD ?? 0) && g.Num_PK_GRD_CD == subject.Num_ST_GRD_NO);
                examSubjects.Add(ToStudentSubjectInfo(exam, subject, grade, (short)instanceId));
            }
        }

        var subjectCodes = examSubjects.Select(s => s.Num_FK_SUB_CD).Distinct().ToList();

        var studentInfos = _coreService.Tbl_STUDENT_INFO_Repository.Get(c =>
            eligiblePrns.Contains(c.Chr_PK_PRN_NO)).ToList();
        var studentInfoAdrs = _coreService.Tbl_STUDENT_INFO_ADR_Repository.Get(c =>
            eligiblePrns.Contains(c.Chr_FK_PRN_NO)).ToList();
        var studentCourses = _coreService.Tbl_STUDENT_COURSE_Repository.Get(c =>
            eligiblePrns.Contains(c.Chr_FK_PRN_NO)).ToList();

        var branchIds = eligibleExams.Select(s => s.Num_FK_BR_CD).Distinct();
        var branches = _coreService.Tbl_BRANCH_MSTR_Repository.Get(c =>
            branchIds.Contains(c.Num_PK_BR_CD)).ToList();
        var classIds = eligibleExams.Select(s => s.Num_FK_CLASS_CD).Distinct();
        var classes = _coreService.Tbl_CLASS_MSTR_Repository.Get(c =>
            classIds.Contains(c.Num_PK_CLS_CD)).ToList();
        var cgpaList = _coreService.TBL_STUDENT_CGPA_Repository.Get(c =>
            c.Num_FK_INST_NO == instanceId && c.Num_FK_COPRT_NO == viewModel.CoursePartId &&
            eligiblePrns.Contains(c.Chr_FK_PRN_NO)).ToList();
        var subjects = subjectCodes.Count == 0
            ? new List<Tbl_SUBJECT_MSTR>()
            : _coreService.Tbl_SUBJECT_MSTR_Repository.Get(c =>
                subjectCodes.Contains(c.Num_PK_SUB_CD)).ToList();

        var subjectCategories = subjectCodes.Count == 0
            ? new List<Tbl_SUBJECT_CAT_MSTR>()
            : _coreService.Tbl_SUBJECT_CAT_MSTR_Repository.Get(c =>
                c.Num_FK_COPRT_NO == viewModel.CoursePartId &&
                subjectCodes.Contains(c.Num_FK_SUB_CD)).ToList();

        var studentCatMarks = subjectCodes.Count == 0
            ? new List<Tbl_STUDENT_CAT_MARKS>()
            : _coreService.Tbl_STUDENT_CAT_MARKS_Repository.Get(m =>
                m.Num_FK_INST_NO == instanceId &&
                eligiblePrns.Contains(m.Var_FK_PRN_NO) &&
                subjectCodes.Contains(m.Num_FK_SUB_CD) &&
                m.Var_ST_PH_STS == "A").ToList();

        var examCentreName = string.Empty;
        if (viewModel.CentreId is > 0)
        {
            var centreId = (short)viewModel.CentreId.Value;
            examCentreName = _coreService.TBL_DISTANCE_CENTERS_Repository
                .Get(c => c.Num_PK_DistCenter_ID == centreId)
                .FirstOrDefault()?.DIST_CENT_NAME ?? string.Empty;
        }

        return new AbcExportContext
        {
            InstanceId = instanceId,
            SelectedCoursePartId = (short)(viewModel.CoursePartId ?? 0),
            Instance = instance,
            College = college,
            Course = course,
            CoursePart = coursePart,
            Schedule = schedule,
            EligibleExams = eligibleExams,
            ExamSubjects = examSubjects,
            StudentInfos = studentInfos,
            StudentInfoAdrs = studentInfoAdrs,
            StudentCourses = studentCourses,
            Branches = branches,
            Classes = classes,
            CgpaList = cgpaList,
            Subjects = subjects,
            SubjectCategories = subjectCategories,
            StudentCatMarks = studentCatMarks,
            ExamCentreName = examCentreName
        };
    }

    private static object FormatComponentValue(int? value)
    {
        return value.HasValue ? value.Value : (object)"-";
    }

    private static int? SumCategoryMax(IEnumerable<Tbl_SUBJECT_CAT_MSTR> categories, int[] categoryIds)
    {
        var matched = categories.Where(c => categoryIds.Contains(c.Num_FK_CAT_CD)).ToList();
        if (matched.Count == 0)
            return null;
        return matched.Sum(c => (int)c.Num_CAT_MAX_MRK);
    }

    private static int? SumCategoryMarks(IEnumerable<Tbl_STUDENT_CAT_MARKS> marks, int[] categoryIds)
    {
        var matched = marks.Where(m => categoryIds.Contains(m.Num_FK_CAT_CD)).ToList();
        if (matched.Count == 0)
            return null;
        return matched.Sum(m => m.Num_ST_PH_MRK ?? 0);
    }

    private List<Dictionary<string, object>> BuildAbcRows(AbcViewModel viewModel, AbcExportContext context, string folderPath)
    {
        var rows = new List<Dictionary<string, object>>();
        foreach (var exam in context.EligibleExams)
        {
            var groupSubjects = context.ExamSubjects
                .Where(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO)
                .OrderBy(s => s.Num_FK_SUB_CD)
                .ToList();

            var studentInfo = context.StudentInfos.FirstOrDefault(s => s.Chr_PK_PRN_NO == exam.Chr_FK_PRN_NO);
            var studentInfoAdr = context.StudentInfoAdrs.FirstOrDefault(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO);
            var studentCourse = context.StudentCourses.FirstOrDefault(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO);
            var studentClass = context.Classes.FirstOrDefault(s => s.Num_PK_CLS_CD == exam.Num_FK_CLASS_CD);
            var cgpa = context.CgpaList.FirstOrDefault(c => c.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO);
            var branch = context.Branches.FirstOrDefault(b => b.Num_PK_BR_CD == exam.Num_FK_BR_CD);
            var isImageValid = IsValidImage(studentInfoAdr?.Ima_ST_PHOTO, viewModel.IgnorePhotos);
            var photoFileName = isImageValid ? $"{exam.Chr_FK_PRN_NO}.jpg" : string.Empty;
            var row = new Dictionary<string, object>
            {
                {"ORG_CODE", context.College?.Num_PK_COLLEGE_CD ?? 0},
                {"ORG_NAME", context.College?.Var_CL_COLLEGE_NM1 ?? string.Empty},
                {"ACADEMIC_COURSE_ID", context.Course.Num_PK_CO_CD},
                {"COURSE_NAME" , context.Course.Var_CO_NM ?? string.Empty},
                {"STREAM",branch?.Var_BR_NM_ABC ?? string.Empty},
                { "SESSION",  context.Instance?.Var_INST_REM ?? string.Empty},

                {"REGN_NO", exam.Chr_FK_PRN_NO ?? string.Empty},
                {"PHOTO", photoFileName},
                {"RROLL", exam.Num_ST_SEAT_NO ?? 0},

                {"CNAME", studentInfo?.Var_ST_NM ?? string.Empty},
                {"AADHAAR_NAME", studentInfoAdr?.AADHAAR_NAME ?? string.Empty},
                {"GENDER", studentInfo?.Chr_ST_SEX_CD ?? string.Empty},
                {"DOB", studentInfo?.Dtm_ST_DOB_DT.ToInt() <= 0 ? $"{new DateTime(1990, 1, 1):dd-MM-yyyy}"
                    : $"{new DateTime(studentInfo.Dtm_ST_DOB_YEAR.ToInt(), studentInfo.Dtm_ST_DOB_MONTH.ToInt(), studentInfo.Dtm_ST_DOB_DT.ToInt()):dd-MM-yyyy}"},
                {"MRKS_REC_STATUS", "O"},
                {"RESULT", GetClassCode(studentClass, exam.Chr_ST_YR_RES, context.CoursePart)},

                {"YEAR", context.Instance?.Num_INST_YEAR ?? 0},
                {"MONTH", new DateTimeFormatInfo().GetMonthName(context.Instance?.Num_INST_MONTH ?? 0)},

                {"DOI", $"{context.Schedule?.Dtm_Result_Date ?? new DateTime(1990, 1, 1):dd/MM/yyyy}"},

                {"SEM", RomanNumerals.Convert.ToRomanNumerals(exam.Num_COPRT_SEMI_NO ?? 0)},

                {"CGPA", context.CoursePart.Chr_COPRT_CLASS_FLG == "Y" ? ((cgpa?.Num_CGPA_AVG ?? 0) + (cgpa.Num_CGPA_GRACE ?? 0)).ToString(CultureInfo.InvariantCulture) : string.Empty},
                {"SGPA", cgpa?.Num_CGPA ?? 0},

                {"ABC_ACCOUNT_ID",  studentInfoAdr?.Chr_Abc ?? string.Empty},

                {"TOT_GRADE_POINTS", groupSubjects.Sum(g => g.Num_GRD_POINTS) ?? 0},

                {"TOT_CREDIT", cgpa?.Num_TOTAL_CREDITS ?? 0},
                {"TOT_CREDIT_POINTS", cgpa?.Num_GRADE_POINTS ?? 0},
                {"ADMISSION_YEAR", studentCourse?.Chr_ST_REG_YEAR},
                { "NCRF_LEVEL", context.CoursePart.Chr_NCRFLevel ?? string.Empty},
            };

            var index = 1;
            double totalSubjectCredits = 0;
            double totalCreditPoints = 0;
            foreach (var groupSubject in groupSubjects)
            {
                var subject = context.Subjects.FirstOrDefault(s => s.Num_PK_SUB_CD == groupSubject.Num_FK_SUB_CD);
                if (null == subject) continue;

                var subjectCredits = groupSubject.Chr_ST_SUB_RES != "P" ? 0 : subject.Num_SUBJECT_CREDIT ?? 0;
                var subjectCreditPoints = (groupSubject?.Num_GRD_POINTS ?? 0) * subjectCredits;
                var subjectEligibility = groupSubject.Chr_ST_SUB_RES == "P" ? "Y" : "N";
                totalSubjectCredits += subjectCredits;
                totalCreditPoints += subjectCreditPoints.ToDouble();

                row.Add($"SUB{index}", subject?.Num_PK_SUB_CD.ToString());
                row.Add($"SUB{index}NM", subject?.Var_SUBJECT_NM ?? string.Empty);
                row.Add($"SUB{index}_GRADE", groupSubject?.Var_GRD_NM ?? string.Empty);
                row.Add($"SUB{index}_GRADE_POINTS", groupSubject?.Num_GRD_POINTS.ToString());
                row.Add($"SUB{index}_CREDIT", subjectCredits.ToString(CultureInfo.InvariantCulture));
                row.Add($"SUB{index}_CREDIT_ELIGIBILITY", subjectEligibility);
                row.Add($"SUB{index}_CREDIT_POINTS", subjectCreditPoints);

                index++;
            }

            if (isImageValid)
                WriteImage($"{folderPath}/{photoFileName}", studentInfoAdr.Ima_ST_PHOTO);

            row["TOT_CREDIT"] = totalSubjectCredits;
            row["TOT_CREDIT_POINTS"] = totalCreditPoints;

            rows.Add(row);
        }

        return rows;
    }

    private List<Dictionary<string, object>> BuildStatementOfMarksRows(AbcExportContext context)
    {
        var rows = new List<Dictionary<string, object>>();
        foreach (var exam in context.EligibleExams)
        {
            var groupSubjects = context.ExamSubjects
                .Where(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO)
                .OrderBy(s => s.Num_FK_SUB_CD)
                .ToList();

            var studentInfo = context.StudentInfos.FirstOrDefault(s => s.Chr_PK_PRN_NO == exam.Chr_FK_PRN_NO);
            var studentInfoAdr = context.StudentInfoAdrs.FirstOrDefault(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO);
            var studentCourse = context.StudentCourses.FirstOrDefault(s => s.Chr_FK_PRN_NO == exam.Chr_FK_PRN_NO);
            var studentClass = context.Classes.FirstOrDefault(s => s.Num_PK_CLS_CD == exam.Num_FK_CLASS_CD);
            var branch = context.Branches.FirstOrDefault(b => b.Num_PK_BR_CD == exam.Num_FK_BR_CD);

            var row = new Dictionary<string, object>
            {
                ["ORG_NAME"] = context.College?.Var_CL_COLLEGE_NM1 ?? string.Empty,
                ["ACADEMIC_COURSE_ID"] = context.Course?.Num_PK_CO_CD ?? 0,
                ["COURSE_NAME"] = context.Course?.Var_CO_NM ?? string.Empty,
                ["BATCH"] = string.Empty,
                ["STREAM"] = branch?.Var_BR_NM_ABC ?? string.Empty,
                ["STREAM_L"] = string.Empty,
                ["SESSION"] = context.Instance?.Var_INST_REM ?? string.Empty,
                ["REGN_NO"] = exam.Chr_FK_PRN_NO ?? string.Empty,
                ["RROLL"] = exam.Num_ST_SEAT_NO ?? 0,
                ["CNAME"] = studentInfo?.Var_ST_NM ?? string.Empty,
                ["GENDER"] = studentInfo?.Chr_ST_SEX_CD ?? string.Empty,
                ["DOB"] = studentInfo?.Dtm_ST_DOB_DT.ToInt() <= 0
                    ? $"{new DateTime(1990, 1, 1):dd-MM-yyyy}"
                    : $"{new DateTime(studentInfo.Dtm_ST_DOB_YEAR.ToInt(), studentInfo.Dtm_ST_DOB_MONTH.ToInt(), studentInfo.Dtm_ST_DOB_DT.ToInt()):dd-MM-yyyy}",
                ["FNAME"] = string.Empty,
                ["MNAME"] = string.Empty,
                ["PHOTO"] = !string.IsNullOrEmpty(exam.Chr_FK_PRN_NO) ? $"{exam.Chr_FK_PRN_NO}.jpg" : string.Empty,
                ["MRKS_REC_STATUS"] = "O",
                ["RESULT"] = GetClassCode(studentClass, exam.Chr_ST_YR_RES, context.CoursePart),
                ["YEAR"] = context.Instance?.Num_INST_YEAR ?? 0,
                ["MONTH"] = new DateTimeFormatInfo().GetMonthName(context.Instance?.Num_INST_MONTH ?? 0),
                ["DIVISION"] = string.Empty,
                ["GRADE"] = string.Empty,
                ["PERCENT"] = string.Empty,
                ["DOI"] = $"{context.Schedule?.Dtm_Result_Date ?? new DateTime(1990, 1, 1):dd/MM/yyyy}",
                ["SEM"] = RomanNumerals.Convert.ToRomanNumerals(exam.Num_COPRT_SEMI_NO ?? 0),
                ["EXAM_TYPE"] = string.Empty,
                ["TOT"] = string.Empty,
                ["TOT_MRKS"] = string.Empty,
                ["GRAND_TOT_MAX"] = string.Empty,
                ["GRAND_TOT_MRKS"] = string.Empty,
                ["REMARKS"] = string.Empty,
                ["ABC_ACCOUNT_ID"] = studentInfoAdr?.Chr_Abc ?? string.Empty,
                ["ADMISSION_YEAR"] = studentCourse?.Chr_ST_REG_YEAR ?? string.Empty,
                ["NCRF_LEVEL"] = context.CoursePart?.Chr_NCRFLevel ?? string.Empty,
                ["EXAM_CENTRE"] = context.ExamCentreName ?? string.Empty,
                ["TERM_TYPE"] = string.Empty
            };

            var index = 1;
            var totalMax = 0;
            var totalMarks = 0;
            var hasTotMax = false;
            var hasTotMarks = false;

            foreach (var groupSubject in groupSubjects)
            {
                var subject = context.Subjects.FirstOrDefault(s => s.Num_PK_SUB_CD == groupSubject.Num_FK_SUB_CD);
                if (null == subject) continue;

                var categories = context.SubjectCategories
                    .Where(c => c.Num_FK_SUB_CD == groupSubject.Num_FK_SUB_CD &&
                                c.Num_FK_COPRT_NO == groupSubject.Num_FK_COPRT_NO)
                    .ToList();
                var marks = context.StudentCatMarks
                    .Where(m => m.Var_FK_PRN_NO == exam.Chr_FK_PRN_NO &&
                                m.Num_FK_SUB_CD == groupSubject.Num_FK_SUB_CD &&
                                m.Num_FK_INST_NO == groupSubject.SourceInstanceId)
                    .ToList();

                var thMax = SumCategoryMax(categories, TheoryCategoryIds);
                var prMax = SumCategoryMax(categories, PracticalCategoryIds.Except(CeCategoryIds).ToArray());
                var ceMax = SumCategoryMax(categories, CeCategoryIds);
                var thMarks = SumCategoryMarks(marks, TheoryCategoryIds);
                var prMarks = SumCategoryMarks(marks, PracticalCategoryIds.Except(CeCategoryIds).ToArray());
                var ceMarks = SumCategoryMarks(marks, CeCategoryIds);
                var subjectTot = groupSubject.Num_ST_SUB_MRK;

                if (thMax.HasValue) { totalMax += thMax.Value; hasTotMax = true; }
                if (prMax.HasValue) { totalMax += prMax.Value; hasTotMax = true; }
                if (ceMax.HasValue) { totalMax += ceMax.Value; hasTotMax = true; }
                if (subjectTot.HasValue)
                {
                    totalMarks += subjectTot.Value;
                    hasTotMarks = true;
                }

                row[$"SUB{index}NM"] = subject.Var_SUBJECT_NM ?? string.Empty;
                row[$"SUB{index}"] = subject.Num_PK_SUB_CD.ToString();
                row[$"SUB{index}_TH_MAX"] = FormatComponentValue(thMax);
                row[$"SUB{index}_PR_MAX"] = FormatComponentValue(prMax);
                row[$"SUB{index}_CE_MAX"] = FormatComponentValue(ceMax);
                row[$"SUB{index}_TH_MRKS"] = FormatComponentValue(thMarks);
                row[$"SUB{index}_PR_MRKS"] = FormatComponentValue(prMarks);
                row[$"SUB{index}_CE_MRKS"] = FormatComponentValue(ceMarks);
                row[$"SUB{index}_TOT"] = FormatComponentValue(subjectTot);

                index++;
            }

            if (hasTotMax)
                row["TOT"] = totalMax;
            if (hasTotMarks)
                row["TOT_MRKS"] = totalMarks;
            if (hasTotMax && hasTotMarks && totalMax > 0)
                row["PERCENT"] = $"{Math.Round(totalMarks * 100.0 / totalMax, 1).ToString(CultureInfo.InvariantCulture)}%";

            rows.Add(row);
        }

        return rows;
    }

    private static List<string> BuildStatementOfMarksHeaders(List<Dictionary<string, object>> rows)
    {
        var maxSubjects = 5;
        if (rows.Count > 0)
        {
            maxSubjects = Math.Max(maxSubjects, rows.Max(r =>
                r.Keys.Where(k => k.StartsWith("SUB", StringComparison.Ordinal) && k.EndsWith("NM", StringComparison.Ordinal))
                    .Select(k =>
                    {
                        var digits = new string(k.Skip(3).TakeWhile(char.IsDigit).ToArray());
                        return int.TryParse(digits, out var n) ? n : 0;
                    }).DefaultIfEmpty(0).Max()));
        }

        var headers = new List<string>(StatementOfMarksFixedHeaders);
        for (var i = 1; i <= maxSubjects; i++)
        {
            headers.Add($"SUB{i}NM");
            headers.Add($"SUB{i}");
            headers.Add($"SUB{i}_TH_MAX");
            headers.Add($"SUB{i}_PR_MAX");
            headers.Add($"SUB{i}_CE_MAX");
            headers.Add($"SUB{i}_TH_MRKS");
            headers.Add($"SUB{i}_PR_MRKS");
            headers.Add($"SUB{i}_CE_MRKS");
            headers.Add($"SUB{i}_TOT");
        }

        return headers;
    }

    private static byte[] CreateStatementOfMarksExcel(List<Dictionary<string, object>> rows)
    {
        if (rows.Count <= 0)
            throw new Exception("No students found for export");

        var headers = BuildStatementOfMarksHeaders(rows);
        var excelRows = new List<ExpandoObject>();
        foreach (var row in rows)
        {
            IDictionary<string, object> excelRow = new ExpandoObject();
            foreach (var header in headers)
                excelRow[header] = row.TryGetValue(header, out var value) ? value ?? string.Empty : string.Empty;
            excelRows.Add((ExpandoObject)excelRow);
        }

        using var stream = new MemoryStream();
        var excelMapper = new ExcelMapper();
        excelMapper.Save(stream, excelRows, "StatementOfMarks");
        return stream.ToArray();
    }
    #endregion

    #region -- Actions --
    [Authorize]
    public ActionResult Create()
    {
        return View(new AbcViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public ActionResult Create(AbcViewModel viewModel, string submitType)
    {
        try
        {
            if (!ModelState.IsValid)
                return View(viewModel);

            var instanceId = HttpContext.Session[ModelConstants.InstanceId].ToInt();
            var context = LoadExportContext(viewModel, instanceId);

            if (string.Equals(submitType, "StatementOfMarks", StringComparison.OrdinalIgnoreCase))
            {
                var statementRows = BuildStatementOfMarksRows(context);
                var excelBytes = CreateStatementOfMarksExcel(statementRows);
                var fileName =
                    $"StatementOfMarks_{instanceId}_{viewModel.CollegeId}_{viewModel.CourseId}_{viewModel.CoursePartId}.xlsx";
                return File(excelBytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }

            var folderPath = GetFolderPath();
            var rows = BuildAbcRows(viewModel, context, folderPath);
            CreateCsvFile(viewModel, rows, instanceId, folderPath);

            var zipFilePath = Path.Combine(Server.MapPath("~/Zip"), "Files.zip");
            if (System.IO.File.Exists(zipFilePath))
                System.IO.File.Delete(zipFilePath);
            ZipFile.CreateFromDirectory(folderPath, zipFilePath);
            var bytes = System.IO.File.ReadAllBytes(zipFilePath);

            return File(bytes, "application/octet-stream", "Files.zip");
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
            LogHandler.LogInfo(LogHandler.GetDetailException(exception));
        }

        return View(viewModel);
    }

    private string CreateCsvFile(AbcViewModel viewModel, List<Dictionary<string, object>> rows, int instanceId, string folderPath)
    {
        if (rows.Count <= 0)
            throw new Exception("No students found for export");
        var dataFileName = $"{instanceId}_{viewModel.CollegeId}_{viewModel.CourseId}_{viewModel.CoursePartId}.csv";
        var dataFilePath = Path.Combine(folderPath, dataFileName);

        WriteCsvFile(dataFilePath, rows);

        return dataFilePath;
    }

    private static bool IsValidImage(byte[] bytes, bool ignorePhotos)
    {
        if (ignorePhotos || bytes is not { Length: > 0 })
            return false;

        try
        {
            using var ms = new MemoryStream(bytes);
            Image.FromStream(ms);
        }
        catch (ArgumentException)
        {
            return false;
        }

        return true;
    }

    private string GetFolderPath()
    {
        var folderPath = Server.MapPath("~/Temp");
        var directory = new DirectoryInfo(folderPath);
        if (!Directory.Exists(folderPath))
            Directory.CreateDirectory(folderPath);
        foreach (var file in directory.GetFiles())
            file.Delete();

        return folderPath;
    }

    private void WriteCsvFile(string filePath, List<Dictionary<string, object>> rows)
    {
        if (rows.Count <= 0) return;

        using var writer = new StreamWriter(filePath);
        using var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture));
        var headers = (rows.OrderBy(r => r.Values.Count)
                .LastOrDefault() ?? throw new Exception("No Data"))
            .Select(r => r.Key).ToList();
        csv.WriteField(headers);
        csv.NextRecord();
        foreach (var row in rows)
        {
            var values = new List<object>(row.Values);
            csv.WriteField(values);
            csv.NextRecord();
        }
    }

    private void WriteImages(string folderPath, List<Dictionary<string, object>> rows)
    {
        if (rows.Count <= 0) return;

        foreach (var row in rows)
        {
            var filePath = $"{folderPath}/{row["REGN_NO"] as string}.jpg";
            WriteImage(filePath, row["PHOTO"] as byte[]);
        }
    }

    private void WriteImage(string filePath, byte[] imageBytes = null)
    {
        if (null == imageBytes) return;

        using (var ms = new MemoryStream(imageBytes))
        {
            var image = Image.FromStream(ms);
            image.Save(filePath, ImageFormat.Jpeg);
        }
    }

    #endregion
}

public class AbcExportContext
{
    public int InstanceId { get; set; }
    public short SelectedCoursePartId { get; set; }
    public Tbl_SYS_INST Instance { get; set; }
    public Tbl_COLLEGE_MSTR College { get; set; }
    public Tbl_COURSE_MSTR Course { get; set; }
    public Tbl_COURSE_PART_MSTR CoursePart { get; set; }
    public Tbl_EXAM_SCHEDULE_MSTR Schedule { get; set; }
    public List<TBL_STUDENT_EXAMS> EligibleExams { get; set; }
    public List<StudentSubjectInfo> ExamSubjects { get; set; }
    public List<Tbl_STUDENT_INFO> StudentInfos { get; set; }
    public List<Tbl_STUDENT_INFO_ADR> StudentInfoAdrs { get; set; }
    public List<Tbl_STUDENT_COURSE> StudentCourses { get; set; }
    public List<Tbl_BRANCH_MSTR> Branches { get; set; }
    public List<Tbl_CLASS_MSTR> Classes { get; set; }
    public List<TBL_STUDENT_CGPA> CgpaList { get; set; }
    public List<Tbl_SUBJECT_MSTR> Subjects { get; set; }
    public List<Tbl_SUBJECT_CAT_MSTR> SubjectCategories { get; set; }
    public List<Tbl_STUDENT_CAT_MARKS> StudentCatMarks { get; set; }
    public string ExamCentreName { get; set; }
}

public class StudentSubjectInfo
{
    public short Num_FK_INST_NO { get; set; }
    public short SourceInstanceId { get; set; }
    public string Chr_FK_PRN_NO { get; set; }
    public long? Num_ST_SEAT_NO { get; set; }
    public short? Num_FK_CO_CD { get; set; }
    public short Num_FK_COPRT_NO { get; set; }
    public short? Num_FK_BR_CD { get; set; }
    public short? Num_FK_CLASS_CD { get; set; }
    public string Chr_ST_YR_RES { get; set; }
    public short? Num_COPRT_SEMI_NO { get; set; }
    public int Num_FK_SUB_CD { get; set; }
    public string Chr_ST_SUB_RES { get; set; }
    public short? Num_ST_SUB_MRK { get; set; }
    public short? Num_PK_GRD_CD { get; set; }
    public string Var_GRD_NM { get; set; }
    public double? Num_GRD_POINTS { get; set; }
}
