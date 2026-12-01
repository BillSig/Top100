using ExcelEditorLibrary.Models;

namespace ExcelEditorLibrary.Tests
{
    public class GreatestHitModelTests
    {
        [Theory]
        [InlineData(1, "001 ABBA - SOS")]
        [InlineData(42, "042 ABBA - SOS")]
        [InlineData(500, "500 ABBA - SOS")]
        [InlineData(1000, "1000 ABBA - SOS")]
        public void DisplayName_PadsPositionToThreeDigits(int position, string expected)
        {
            var hit = new GreatestHitModel { Position = position, BandName = "ABBA", SongTitle = "SOS" };

            Assert.Equal(expected, hit.DisplayName);
        }

        [Fact]
        public void DisplayName_KeepsOriginalCharacters()
        {
            var hit = new GreatestHitModel { Position = 7, BandName = "AC/DC", SongTitle = "T.N.T." };

            Assert.Equal("007 AC/DC - T.N.T.", hit.DisplayName);
        }

        [Fact]
        public void TargetFileName_IsSanitizedDisplayName()
        {
            var hit = new GreatestHitModel { Position = 7, BandName = "AC/DC", SongTitle = "T.N.T." };

            Assert.Equal("007 AC_DC - T.N.T", hit.TargetFileName);
        }

        [Fact]
        public void TargetFileName_EqualsDisplayName_WhenNothingIsInvalid()
        {
            var hit = new GreatestHitModel { Position = 1, BandName = "Queen", SongTitle = "Bohemian Rhapsody" };

            Assert.Equal(hit.DisplayName, hit.TargetFileName);
        }

        [Fact]
        public void TargetFileName_FollowsPositionChanges()
        {
            var hit = new GreatestHitModel { Position = 5, BandName = "Queen", SongTitle = "Bohemian Rhapsody" };

            hit.Position = 2;

            Assert.Equal("002 Queen - Bohemian Rhapsody", hit.TargetFileName);
        }
    }
}
