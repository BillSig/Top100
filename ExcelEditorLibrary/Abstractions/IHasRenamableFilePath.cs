namespace ExcelEditorLibrary.Abstractions
{
    /// <summary>
    /// Models whose physical file can be renamed to a desired name.
    /// </summary>
    public interface IHasRenamableFilePath
    {
        /// <summary>
        /// Full path of the existing physical file. Updated after a successful rename.
        /// </summary>
        string FilePath { get; set; }

        /// <summary>
        /// Desired file name, without extension.
        /// </summary>
        string TargetFileName { get; }
    }
}