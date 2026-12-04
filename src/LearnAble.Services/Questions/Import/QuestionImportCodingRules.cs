using System.Globalization;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.Questions.Import;

internal static class QuestionImportCodingRules
{
    public static void Attach(QuestionImportDocument document, List<QuestionImportRowDto> questions, List<QuestionImportIssue> errors)
    {
        if (document.CodingSheets is null)
        {
            return;
        }

        var keys = document.Rows.Select(row => row.Cells[17].Trim()).ToArray();
        var codingKeys = keys.Where((_, index) => questions[index].QuestionType == QuestionType.Coding)
            .Where(ValidKey).ToLookup(key => key, StringComparer.OrdinalIgnoreCase);
        var sheets = document.CodingSheets.ToDictionary(
            pair => pair.Key, pair => pair.Value.ToLookup(row => row.Cells[0].Trim(), StringComparer.OrdinalIgnoreCase));
        foreach (var (sheet, groups) in sheets)
        {
            foreach (var group in groups.Where(group => !codingKeys.Contains(group.Key)))
            {
                foreach (var row in group)
                {
                    errors.Add(new(row.RowNumber, "Question Key", "UNKNOWN_CODING_KEY", "Reference a Coding question in Questions.", sheet));
                }
            }
        }
        for (var index = 0; index < questions.Count; index++)
        {
            var question = questions[index];
            var key = keys[index];
            if (question.QuestionType != QuestionType.Coding)
            {
                if (key.Length != 0)
                {
                    errors.Add(new(question.RowNumber, "Question Key", "CODING_KEY_ONLY", "Use Question Key only on Coding questions."));
                }
                continue;
            }
            if (!ValidKey(key) || codingKeys[key].Count() != 1)
            {
                errors.Add(new(question.RowNumber, "Question Key", "INVALID_CODING_KEY", "Use a unique key of 1–64 letters, digits, underscores or hyphens."));
                continue;
            }

            var definition = Read(
                sheets[QuestionImportWorkbook.SettingsSheet][key].ToList(),
                sheets[QuestionImportWorkbook.StarterSheet][key].ToList(),
                sheets[QuestionImportWorkbook.TestsSheet][key].ToList(), errors);
            if (definition is null)
            {
                errors.Add(new(question.RowNumber, "Question Key", "INVALID_CODING_SETTINGS", "Provide valid settings, at least one language, and 2–20 tests including public and hidden cases."));
            }
            questions[index] = question with { Coding = definition };
        }
    }

    private static bool ValidKey(string key) => key.Length is >= 1 and <= 64 &&
        key.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');

    private static CodingQuestionDefinition? Read(List<QuestionImportRawRow> settings, List<QuestionImportRawRow> starters,
        List<QuestionImportRawRow> tests, List<QuestionImportIssue> errors)
    {
        if (settings.Count != 1)
        {
            return null;
        }
        var cells = settings[0].Cells;
        var cpuValid = decimal.TryParse(cells[4].Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var cpu) && cpu is > 0 and <= 2;
        var wallValid = decimal.TryParse(cells[5].Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var wall) && wall >= cpu && wall <= 5;
        var memoryValid = Integer(cells[6], out var memory) && memory is > 0 and <= 128000;
        if (!cpuValid || !wallValid || !memoryValid)
        {
            var column = !cpuValid ? "CPU Seconds" : !wallValid ? "Wall Seconds" : "Memory KB";
            errors.Add(new(settings[0].RowNumber, column, "INVALID_CODING_LIMIT", "Use CPU up to 2 s, wall time between CPU and 5 s, and memory from 1 to 128000 KB.", QuestionImportWorkbook.SettingsSheet));
            return null;
        }

        var valid = true;
        var languages = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in starters)
        {
            var language = row.Cells[1].Trim();
            if (!CodingQuestionRules.IsValidSource(language, row.Cells[2]) || !languages.TryAdd(language, row.Cells[2]))
            {
                valid = false;
                errors.Add(new(row.RowNumber, "Language Code", "INVALID_STARTER_CODE", "Use a supported language once and starter code within the supported limit.", QuestionImportWorkbook.StarterSheet));
            }
        }
        var cases = new List<CodingTestCase>();
        foreach (var row in tests)
        {
            if (!Integer(row.Cells[3], out var weight) || weight is < 1 or > 10000)
            {
                valid = false;
                errors.Add(new(row.RowNumber, "Weight", "INVALID_TEST_WEIGHT", "Weight must be between 1 and 10000.", QuestionImportWorkbook.TestsSheet));
                continue;
            }
            if (!bool.TryParse(row.Cells[4].Trim(), out var isPublic))
            {
                valid = false;
                errors.Add(new(row.RowNumber, "Is Public", "INVALID_TEST_VISIBILITY", "Use TRUE or FALSE.", QuestionImportWorkbook.TestsSheet));
                continue;
            }
            if (row.Cells[1].Length > 8192 || row.Cells[2].Length > 8192 || row.Cells[1].Contains('\0') || row.Cells[2].Contains('\0'))
            {
                valid = false;
                errors.Add(new(row.RowNumber, row.Cells[1].Length > 8192 || row.Cells[1].Contains('\0') ? "Input" : "Expected Output",
                    "INVALID_TEST_TEXT", "Use at most 8192 characters without NUL characters.", QuestionImportWorkbook.TestsSheet));
                continue;
            }
            cases.Add(new(row.Cells[1], row.Cells[2], weight, isPublic));
        }
        var definition = new CodingQuestionDefinition(cells[1].Trim(), cells[2].Trim(), cells[3], "", cpu, wall, memory, cases, languages);
        return valid && CodingQuestionRules.IsValid(definition) ? definition : null;
    }

    private static bool Integer(string value, out int result) =>
        int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out result);
}
