using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

public sealed class GenerateRemoteXLanguages : Task
{
    public ITaskItem[] Sources { get; set; }
    public string OutputDirectory { get; set; }

    // A quoted field can contain semicolons, doubled quotes and blank lines.
    // Accept the trailing empty column used by older translations.
    private const string Field = "(?:\"((?:[^\"]|\"\")*)\"|([^;\"\\n]*))";
    private static readonly Regex Record = new Regex(@"\G" + Field + ";" + Field + @";?(?:\n|\z)");

    private static Dictionary<string, string> Read(string path)
    {
        var text = File.ReadAllText(path, new UTF8Encoding(false, true)).Replace("\r\n", "\n").Replace('\r', '\n');
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        int line = 1;
        for (int pos = 0; pos < text.Length; )
        {
            if (text[pos] == '\n') { pos++; line++; continue; }
            var match = Record.Match(text, pos);
            if (!match.Success)
                throw new InvalidDataException($"{path}({line}): expected key;translation with CSV quoting.");
            string Decode(int index) => match.Groups[index].Success
                ? match.Groups[index].Value.Replace("\"\"", "\"").Replace("\n", "\\n")
                : match.Groups[index + 1].Value;
            var key = Decode(1);
            if (string.IsNullOrWhiteSpace(key) || values.ContainsKey(key))
                throw new InvalidDataException($"{path}({line}): empty or duplicate key '{key}'.");
            values.Add(key, Decode(3));
            pos += match.Length;
            line += match.Value.Count(c => c == '\n');
        }
        foreach (var key in new[] { "key", "language_code-ISO", "language_code-google", "language_name" })
            if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                throw new InvalidDataException($"{path}: missing metadata '{key}'.");
        if (!string.Equals(values["key"], Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{path}: language key does not match file name.");
        return values;
    }

    private void Write(string name, string content)
    {
        var path = Path.Combine(OutputDirectory, name);
        if (!File.Exists(path) || File.ReadAllText(path) != content)
            File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    public override bool Execute()
    {
        try
        {
            Directory.CreateDirectory(OutputDirectory);
            var languages = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var source in Sources)
            {
                var code = Path.GetFileNameWithoutExtension(source.ItemSpec);
                if (!Regex.IsMatch(code, "^[a-z0-9]+(-[a-z0-9]+)*$"))
                    throw new InvalidDataException($"Invalid language file name: {source.ItemSpec}");
                languages.Add(code, Read(source.ItemSpec));
            }
            if (!languages.TryGetValue("en-us", out var english))
                throw new InvalidDataException("Missing en-us.csv.");

            var list = new StringBuilder("public static class LanguagesResources\n{\n    public static readonly string[] Files = {\n");
            foreach (var language in languages)
            {
                var name = language.Key + ".xaml";
                var xml = new StringBuilder("<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:s=\"clr-namespace:System;assembly=mscorlib\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">\n");
                foreach (var key in language.Value.Keys.Union(english.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (!language.Value.TryGetValue(key, out var value) || string.IsNullOrEmpty(value))
                    {
                        if (!english.TryGetValue(key, out value) || string.IsNullOrEmpty(value))
                            throw new InvalidDataException($"{language.Key}: no translation or English fallback for '{key}'.");
                    }
                    xml.Append("    <s:String x:Key=\"").Append(SecurityElement.Escape(key)).Append("\">")
                       .Append(SecurityElement.Escape(value)).Append("</s:String>\n");
                }
                Write(name, xml.Append("</ResourceDictionary>\n").ToString());
                list.Append("        \"").Append(name).Append("\",\n");
            }
            Write("LanguagesList.g.cs", list.Append("    };\n}\n").ToString());
            return true;
        }
        catch (Exception ex)
        {
            Log.LogErrorFromException(ex);
            return false;
        }
    }
}
