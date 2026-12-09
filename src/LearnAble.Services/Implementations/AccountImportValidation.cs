using System.Globalization;
using System.Net.Mail;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Implementations;

public static class AccountImportValidation
{
    public static List<AccountImportInputRow> Validate(string role, IReadOnlyList<AccountImportInputRow> rows,
        AccountImportReferences references, AccountImportConflicts conflicts, DateTimeOffset now)
    {
        var codeDuplicates = rows.GroupBy(row => row.Values.GetValueOrDefault("UserCode", "")).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        var emailDuplicates = rows.GroupBy(row => row.Values.GetValueOrDefault("Email", ""), StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var codes = conflicts.Codes.ToHashSet(); var emails = conflicts.Emails.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return rows.Select(row =>
        {
            var errors = row.Errors.ToList(); string Value(string field) => row.Values.GetValueOrDefault(field, "");
            void Error(string field, string code) => errors.Add(new(field, code));
            void Text(string field, int max, bool required = false)
            {
                if (required && string.IsNullOrWhiteSpace(Value(field))) { Error(field, "REQUIRED"); }
                if (Value(field).Length > max) { Error(field, "TOO_LONG"); }
            }
            Text("UserCode", 20, true); Text("FullName", 150, true); Text("Email", 255, true); Text("Phone", 20); Text("Gender", 10);
            if (Value("Gender") is not ("" or "Male" or "Female" or "Other")) { Error("Gender", "INVALID_VALUE"); }
            if (!MailAddress.TryCreate(Value("Email"), out var address) || address.Address != Value("Email") || !Value("Email").Contains('@')) { Error("Email", "INVALID_EMAIL"); }
            if (codeDuplicates.Contains(Value("UserCode"))) { Error("UserCode", "DUPLICATE_IN_FILE"); }
            if (emailDuplicates.Contains(Value("Email"))) { Error("Email", "DUPLICATE_IN_FILE"); }
            if (codes.Contains(Value("UserCode"))) { Error("UserCode", "ALREADY_IN_USE"); }
            if (emails.Contains(Value("Email"))) { Error("Email", "ALREADY_IN_USE"); }
            foreach (var field in new[] { "DateOfBirth", "HireDate" })
            {
                if (Value(field) == "") { continue; }
                if (!DateOnly.TryParseExact(Value(field), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                    (field == "DateOfBirth" ? date >= DateOnly.FromDateTime(now.UtcDateTime) : date > DateOnly.FromDateTime(now.UtcDateTime))) { Error(field, "INVALID_DATE"); }
            }
            if (role == "Student")
            {
                var major = references.Majors.SingleOrDefault(major => major.Code == Value("MajorCode"));
                var curriculum = references.Curricula.SingleOrDefault(curriculum => curriculum.Code == Value("CurriculumCode"));
                if (major is null) { Error("MajorCode", "INVALID_REFERENCE"); }
                if (curriculum is null || major is null || curriculum.MajorId != major.Id) { Error("CurriculumCode", "INVALID_REFERENCE"); }
                if (Value("IntakeYear") != "" &&
                    (!short.TryParse(Value("IntakeYear"), NumberStyles.None, CultureInfo.InvariantCulture, out var year) || year < 2000 || year > 2100))
                { Error("IntakeYear", "INVALID_YEAR"); }
            }
            if (role == "Lecturer")
            {
                Text("AcademicRank", 50); Text("OfficeRoom", 50);
                if (Value("DepartmentCode") != "" && !references.Departments.Any(department => department.Code == Value("DepartmentCode"))) { Error("DepartmentCode", "INVALID_REFERENCE"); }
            }
            return row with { Errors = errors.Distinct().ToList() };
        }).ToList();
    }
}
