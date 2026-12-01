namespace ExcelEditorLibrary.Utilities
{
    public static class FileNameSanitizer
    {
        // Windows rules, listed explicitly so results don't depend on the OS
        // the tests run on (Path.GetInvalidFileNameChars() returns only '/' and '\0' on Linux).
        private static readonly char[] InvalidChars =
            "<>:\"/\\|?*".ToCharArray()
            .Concat(Enumerable.Range(0, 32).Select(i => (char)i))
            .ToArray();

        public static string Sanitize(string name, char replacement = '_')
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name is empty.", nameof(name));

            var chars = name.Select(c => InvalidChars.Contains(c) ? replacement : c).ToArray();
            return new string(chars).Trim().TrimEnd('.', ' ');
        }
    }
}