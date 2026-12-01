using ExcelEditorLibrary.Utilities;

namespace ExcelEditorLibrary.Tests
{
    public class FileNameSanitizerTests
    {
        [Theory]
        [InlineData("AC/DC", "AC_DC")]
        [InlineData("back\\slash", "back_slash")]
        [InlineData("What's Up?", "What's Up_")]
        [InlineData("Who: Me", "Who_ Me")]
        [InlineData("a<b>c", "a_b_c")]
        [InlineData("\"Quoted\"", "_Quoted_")]
        [InlineData("pipe|star*", "pipe_star_")]
        [InlineData("tab\there", "tab_here")]
        [InlineData("control\u0001char", "control_char")]
        public void Sanitize_ReplacesInvalidCharacters(string input, string expected)
        {
            Assert.Equal(expected, FileNameSanitizer.Sanitize(input));
        }

        [Theory]
        [InlineData("T.N.T.", "T.N.T")]
        [InlineData("Trailing dots...", "Trailing dots")]
        [InlineData("Trailing dot and space. ", "Trailing dot and space")]
        [InlineData("  padded  ", "padded")]
        public void Sanitize_TrimsSpacesAndTrailingDots(string input, string expected)
        {
            Assert.Equal(expected, FileNameSanitizer.Sanitize(input));
        }

        [Theory]
        [InlineData("001 Queen - Bohemian Rhapsody")]
        [InlineData("Guns N' Roses - Sweet Child O' Mine")]
        [InlineData("Μάνος Χατζιδάκις - Τα παιδιά του Πειραιά")]
        [InlineData("Mötley Crüe - Kickstart My Heart (Live) [HD]")]
        public void Sanitize_LeavesValidNamesUnchanged(string input)
        {
            Assert.Equal(input, FileNameSanitizer.Sanitize(input));
        }

        [Fact]
        public void Sanitize_UsesCustomReplacementCharacter()
        {
            Assert.Equal("AC-DC", FileNameSanitizer.Sanitize("AC/DC", '-'));
        }

        [Fact]
        public void Sanitize_IsIdempotent()
        {
            var once = FileNameSanitizer.Sanitize("AC/DC - T.N.T.?");
            Assert.Equal(once, FileNameSanitizer.Sanitize(once));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Sanitize_Throws_WhenNameIsEmpty(string? input)
        {
            Assert.Throws<ArgumentException>(() => FileNameSanitizer.Sanitize(input!));
        }
    }
}
