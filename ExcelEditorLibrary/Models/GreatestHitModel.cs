using ExcelEditorLibrary.Abstractions;
using ExcelEditorLibrary.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ExcelEditorLibrary.Models
{
    public class GreatestHitModel : IHasSearchableFilePath, IHasRenamableFilePath
    {
        public int Position { get; set; }
        public string BandName { get; set; }
        public string SongTitle { get; set; }
        public string VideoLink { get; set; }
        public string FilePath { get; set; }
        public bool IsLocked { get; set; }

        /// <summary>
        /// The raw (diplsay) name built from the song's data
        /// </summary>
        public string DisplayName
        {
            get
            {
                return $"{Position:000} {BandName} - {SongTitle}";
            }
        }

        /// <summary>
        /// The display name made safe to use as a Windows file name
        /// </summary>
        public string TargetFileName
        {
            get
            {
                return FileNameSanitizer.Sanitize(DisplayName);
            }
        }

        public IEnumerable<string> GetSearchTokens()
        {
            return new[] { BandName, SongTitle };
        }

        public void OnFilePathMatched()
        {
            IsLocked = true;
        }
    }
}
