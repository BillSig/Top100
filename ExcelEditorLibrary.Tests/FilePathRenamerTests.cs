using ExcelEditorLibrary.Abstractions;
using ExcelEditorLibrary.Models;
using ExcelEditorLibrary.Services;

namespace ExcelEditorLibrary.Tests
{
    public class FilePathRenamerTests : IDisposable
    {
        private readonly string testFolder;

        public FilePathRenamerTests()
        {
            testFolder = Path.Combine(Path.GetTempPath(), "FilePathRenamerTests_" + Guid.NewGuid());
            Directory.CreateDirectory(testFolder);
        }

        public void Dispose()
        {
            if (Directory.Exists(testFolder))
            {
                Directory.Delete(testFolder, recursive: true);
            }
        }

        private class FakeRenamableItem : IHasRenamableFilePath
        {
            public string FilePath { get; set; } = string.Empty;
            public string TargetFileName { get; set; } = string.Empty;
        }

        /// <summary>
        /// Test-only IProgress&lt;T&gt; that invokes the callback synchronously and in order.
        /// </summary>
        private class SynchronousProgress<T> : IProgress<T>
        {
            private readonly Action<T> callback;

            public SynchronousProgress(Action<T> callback)
            {
                this.callback = callback;
            }

            public void Report(T value) => callback(value);
        }

        #region Helpers

        private string PathOf(string fileName) => Path.Combine(testFolder, fileName);

        private string CreateFile(string fileName, string content = "")
        {
            var path = PathOf(fileName);
            File.WriteAllText(path, content);
            return path;
        }

        /// <summary>
        /// File names currently on disk, with their real casing, sorted.
        /// </summary>
        private string[] FileNamesOnDisk() =>
            Directory.GetFiles(testFolder)
                .Select(p => Path.GetFileName(p)!)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();

        private static FileRenameResult Rename(params IHasRenamableFilePath[] items) =>
            new FilePathRenamer().RenameFiles(items);

        #endregion

        #region Basic rename

        [Fact]
        public void RenameFiles_RenamesFile_AndUpdatesFilePath()
        {
            // Arrange
            var source = CreateFile("queen bohemian.mp4", "content");
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 Queen - Bohemian Rhapsody" };

            // Act
            var result = Rename(item);

            // Assert
            var expected = PathOf("001 Queen - Bohemian Rhapsody.mp4");
            Assert.Equal(1, result.RenamedCount);
            Assert.Empty(result.Failures);
            Assert.Equal(expected, item.FilePath);
            Assert.True(File.Exists(expected));
            Assert.False(File.Exists(source));
            Assert.Equal("content", File.ReadAllText(expected));
        }

        [Theory]
        [InlineData(".mp4")]
        [InlineData(".MP3")]
        [InlineData(".webm")]
        [InlineData("")]
        public void RenameFiles_KeepsOriginalExtension(string extension)
        {
            // Arrange
            var source = CreateFile("old name" + extension);
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 Band - Song" };

            // Act
            Rename(item);

            // Assert
            Assert.Equal(PathOf("001 Band - Song" + extension), item.FilePath);
            Assert.Equal(new[] { "001 Band - Song" + extension }, FileNamesOnDisk());
        }

        [Fact]
        public void RenameFiles_KeepsFileInItsOwnFolder()
        {
            // Arrange
            var subFolder = Path.Combine(testFolder, "Videos");
            Directory.CreateDirectory(subFolder);
            var source = Path.Combine(subFolder, "old.mp4");
            File.WriteAllText(source, string.Empty);
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 Band - Song" };

            // Act
            Rename(item);

            // Assert
            Assert.Equal(Path.Combine(subFolder, "001 Band - Song.mp4"), item.FilePath);
            Assert.True(File.Exists(item.FilePath));
        }

        [Fact]
        public void RenameFiles_CountsAlreadyNamedFiles_WithoutTouchingThem()
        {
            // Arrange
            var source = CreateFile("001 Band - Song.mp4");
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 Band - Song" };

            // Act
            var result = Rename(item);

            // Assert
            Assert.Equal(1, result.AlreadyNamedCount);
            Assert.Equal(0, result.RenamedCount);
            Assert.Empty(result.Failures);
            Assert.Equal(source, item.FilePath);
            Assert.Equal(new[] { "001 Band - Song.mp4" }, FileNamesOnDisk());
        }

        [Fact]
        public void RenameFiles_RenamesWhenOnlyCaseDiffers()
        {
            // Arrange
            var source = CreateFile("001 abba - sos.mp4");
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 ABBA - SOS" };

            // Act
            var result = Rename(item);

            // Assert
            Assert.Equal(1, result.RenamedCount);
            Assert.Empty(result.Failures);
            Assert.Equal(PathOf("001 ABBA - SOS.mp4"), item.FilePath);
            Assert.Equal(new[] { "001 ABBA - SOS.mp4" }, FileNamesOnDisk());
        }

        #endregion

        #region Collisions between items of the same batch

        [Fact]
        public void RenameFiles_SwapsTwoFileNames_WithoutCollision()
        {
            // Arrange: A must take B's name and B must take A's name
            var a = CreateFile("a.mp4", "A");
            var b = CreateFile("b.mp4", "B");
            var itemA = new FakeRenamableItem { FilePath = a, TargetFileName = "b" };
            var itemB = new FakeRenamableItem { FilePath = b, TargetFileName = "a" };

            // Act
            var result = Rename(itemA, itemB);

            // Assert
            Assert.Equal(2, result.RenamedCount);
            Assert.Empty(result.Failures);
            Assert.Equal(b, itemA.FilePath);
            Assert.Equal(a, itemB.FilePath);
            Assert.Equal("A", File.ReadAllText(b));
            Assert.Equal("B", File.ReadAllText(a));
            Assert.Equal(new[] { "a.mp4", "b.mp4" }, FileNamesOnDisk()); // no temp files left behind
        }

        [Fact]
        public void RenameFiles_HandlesChainOfShiftedPositions()
        {
            // Arrange: typical result of moving a song from position 4 to 1 (1->2, 2->3, 3->4)
            var items = new[]
            {
                new FakeRenamableItem { FilePath = CreateFile("1.mp4", "one"),   TargetFileName = "2" },
                new FakeRenamableItem { FilePath = CreateFile("2.mp4", "two"),   TargetFileName = "3" },
                new FakeRenamableItem { FilePath = CreateFile("3.mp4", "three"), TargetFileName = "4" },
            };

            // Act
            var result = Rename(items);

            // Assert
            Assert.Equal(3, result.RenamedCount);
            Assert.Empty(result.Failures);
            Assert.Equal(new[] { "2.mp4", "3.mp4", "4.mp4" }, FileNamesOnDisk());
            Assert.Equal("one", File.ReadAllText(PathOf("2.mp4")));
            Assert.Equal("two", File.ReadAllText(PathOf("3.mp4")));
            Assert.Equal("three", File.ReadAllText(PathOf("4.mp4")));
        }

        [Fact]
        public void RenameFiles_RejectsBothItems_WhenTheyHaveTheSameTarget()
        {
            // Arrange
            var a = CreateFile("a.mp4");
            var b = CreateFile("b.mp4");
            var itemA = new FakeRenamableItem { FilePath = a, TargetFileName = "same" };
            var itemB = new FakeRenamableItem { FilePath = b, TargetFileName = "same" };

            // Act
            var result = Rename(itemA, itemB);

            // Assert
            Assert.Equal(0, result.RenamedCount);
            Assert.Equal(2, result.Failures.Count);
            Assert.Equal(a, itemA.FilePath);
            Assert.Equal(b, itemB.FilePath);
            Assert.Equal(new[] { "a.mp4", "b.mp4" }, FileNamesOnDisk());
        }

        [Fact]
        public void RenameFiles_AllowsSameTargetName_WhenExtensionsDiffer()
        {
            // Arrange: same song as audio and video
            var audio = CreateFile("audio.mp3");
            var video = CreateFile("video.mp4");
            var itemAudio = new FakeRenamableItem { FilePath = audio, TargetFileName = "001 Band - Song" };
            var itemVideo = new FakeRenamableItem { FilePath = video, TargetFileName = "001 Band - Song" };

            // Act
            var result = Rename(itemAudio, itemVideo);

            // Assert
            Assert.Equal(2, result.RenamedCount);
            Assert.Empty(result.Failures);
            Assert.Equal(new[] { "001 Band - Song.mp3", "001 Band - Song.mp4" }, FileNamesOnDisk());
        }

        #endregion

        #region Failures

        [Fact]
        public void RenameFiles_Fails_WhenTargetIsOccupiedByFileOutsideTheBatch()
        {
            // Arrange
            var source = CreateFile("old.mp4", "mine");
            var other = CreateFile("001 Band - Song.mp4", "someone else's");
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 Band - Song" };

            // Act
            var result = Rename(item);

            // Assert
            Assert.Equal(0, result.RenamedCount);
            Assert.Single(result.Failures);
            Assert.Equal(source, item.FilePath);
            Assert.Equal("mine", File.ReadAllText(source));
            Assert.Equal("someone else's", File.ReadAllText(other));
        }

        [Fact]
        public void RenameFiles_Fails_WhenSourceFileDoesNotExist()
        {
            // Arrange
            var missing = PathOf("missing.mp4");
            var item = new FakeRenamableItem { FilePath = missing, TargetFileName = "001 Band - Song" };

            // Act
            var result = Rename(item);

            // Assert
            Assert.Equal(0, result.RenamedCount);
            Assert.Single(result.Failures);
            Assert.Equal(missing, item.FilePath);
            Assert.Empty(FileNamesOnDisk());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void RenameFiles_Fails_WhenFilePathIsEmpty(string? filePath)
        {
            // Arrange
            var item = new FakeRenamableItem { FilePath = filePath!, TargetFileName = "001 Band - Song" };

            // Act
            var result = Rename(item);

            // Assert
            Assert.Equal(0, result.RenamedCount);
            Assert.Single(result.Failures);
        }

        [Fact]
        public void RenameFiles_ContinuesWithOtherItems_WhenOneFails()
        {
            // Arrange
            var missingItem = new FakeRenamableItem { FilePath = PathOf("missing.mp4"), TargetFileName = "001 X - Y" };
            var validItem = new FakeRenamableItem { FilePath = CreateFile("old.mp4"), TargetFileName = "002 Band - Song" };

            // Act
            var result = Rename(missingItem, validItem);

            // Assert
            Assert.Equal(1, result.RenamedCount);
            Assert.Single(result.Failures);
            Assert.Equal(PathOf("002 Band - Song.mp4"), validItem.FilePath);
        }

        [Fact]
        public void RenameFiles_LeavesFileUntouched_WhenSourceIsLocked()
        {
            // File locking semantics used here are Windows-specific.
            if (!OperatingSystem.IsWindows()) return;

            // Arrange
            var source = CreateFile("old.mp4");
            var item = new FakeRenamableItem { FilePath = source, TargetFileName = "001 Band - Song" };

            FileRenameResult result;
            using (new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                // Act
                result = Rename(item);
            }

            // Assert
            Assert.Equal(0, result.RenamedCount);
            Assert.Single(result.Failures);
            Assert.Equal(source, item.FilePath);
            Assert.Equal(new[] { "old.mp4" }, FileNamesOnDisk());
        }

        [Fact]
        public void RenameFiles_RollsBack_WhenFinalTargetCannotBeTaken()
        {
            // Windows-only: B is locked, so it can't move to its temp name, and therefore
            // A can't take B's name in phase 2. A must be moved back to its original name.
            if (!OperatingSystem.IsWindows()) return;

            // Arrange
            var a = CreateFile("a.mp4", "A");
            var b = CreateFile("b.mp4", "B");
            var itemA = new FakeRenamableItem { FilePath = a, TargetFileName = "b" };
            var itemB = new FakeRenamableItem { FilePath = b, TargetFileName = "a" };

            FileRenameResult result;
            using (new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                // Act
                result = Rename(itemA, itemB);
            }

            // Assert
            Assert.Equal(0, result.RenamedCount);
            Assert.Equal(2, result.Failures.Count);
            Assert.Equal(a, itemA.FilePath);
            Assert.Equal(b, itemB.FilePath);
            Assert.Equal("A", File.ReadAllText(a));
            Assert.Equal("B", File.ReadAllText(b));
            Assert.Equal(new[] { "a.mp4", "b.mp4" }, FileNamesOnDisk()); // no temp files left behind
        }

        [Fact]
        public void RenameFiles_Throws_WhenItemsIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new FilePathRenamer().RenameFiles(null!));
        }

        #endregion

        #region Progress

        [Fact]
        public void RenameFiles_ReportsProgress_ExactlyOncePerItem()
        {
            // Arrange: one item for every outcome
            CreateFile("001 Occupied - Target.mp4");
            var items = new[]
            {
                new FakeRenamableItem { FilePath = PathOf("missing.mp4"),               TargetFileName = "001 X - Y" },             // missing
                new FakeRenamableItem { FilePath = CreateFile("002 Band - Song.mp4"),   TargetFileName = "002 Band - Song" },       // already named
                new FakeRenamableItem { FilePath = CreateFile("blocked.mp4"),           TargetFileName = "001 Occupied - Target" }, // target occupied
                new FakeRenamableItem { FilePath = CreateFile("old.mp4"),               TargetFileName = "003 Band - Song" },       // renamed
            };

            var reported = new List<int>();
            var progress = new SynchronousProgress<int>(reported.Add);

            // Act
            var result = new FilePathRenamer().RenameFiles(items, progress);

            // Assert
            Assert.Equal(1, result.RenamedCount);
            Assert.Equal(1, result.AlreadyNamedCount);
            Assert.Equal(2, result.Failures.Count);
            Assert.Equal(new[] { 1, 2, 3, 4 }, reported);
        }

        [Fact]
        public void RenameFiles_WithNoItems_ReturnsEmptyResult_AndReportsNothing()
        {
            var reported = new List<int>();

            var result = new FilePathRenamer().RenameFiles(
                Array.Empty<IHasRenamableFilePath>(),
                new SynchronousProgress<int>(reported.Add));

            Assert.Equal(0, result.RenamedCount);
            Assert.Equal(0, result.AlreadyNamedCount);
            Assert.Empty(result.Failures);
            Assert.Empty(reported);
        }

        #endregion

        #region Integration with the real model

        [Fact]
        public void RenameFiles_WithGreatestHitModel_UsesPaddedAndSanitizedName()
        {
            // Arrange
            var source = CreateFile("acdc tnt.mp4");
            var hit = new GreatestHitModel
            {
                Position = 7,
                BandName = "AC/DC",
                SongTitle = "T.N.T.",
                FilePath = source,
                IsLocked = true
            };

            // Act
            var result = Rename(hit);

            // Assert
            Assert.Equal(1, result.RenamedCount);
            Assert.Equal(PathOf("007 AC_DC - T.N.T.mp4"), hit.FilePath);
            Assert.True(File.Exists(hit.FilePath));
        }

        #endregion
    }
}
