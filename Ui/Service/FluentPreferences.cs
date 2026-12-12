namespace _1RM.Service
{
    public static class FluentPreferences
    {
        public static string NormalizeTheme(string? theme) =>
            theme is "Light" or "Dark" ? theme : "System";

        public static bool UseDark(string? theme, bool systemUsesLight) =>
            theme switch { "Dark" => true, "Light" => false, _ => !systemUsesLight };

        public static string NormalizeView(string? view) =>
            view is "Card" or "Tree" ? view : "List";
    }
}
