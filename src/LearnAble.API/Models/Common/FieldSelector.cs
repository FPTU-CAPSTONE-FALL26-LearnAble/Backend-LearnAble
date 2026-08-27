using System.Dynamic;

namespace LearnAble.BE.API.Models.Common;

public static class FieldSelector
{
    public static object Select<T>(T source, IEnumerable<string> fields)
    {
        var result = new ExpandoObject() as IDictionary<string, object?>;
        var fieldSet = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        var properties = typeof(T).GetProperties();

        foreach (var prop in properties)
        {
            if (fieldSet.Contains(prop.Name))
            {
                result[prop.Name] = prop.GetValue(source);
            }
        }

        return result.Count > 0 ? result : source!;
    }
}
