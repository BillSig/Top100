using ExcelEditorLibrary.Abstractions;
using System.Text;

namespace ExcelEditorLibrary.Services
{
    public class FileRenameResult
    {
        public int RenamedCount { get; set; }
        public int AlreadyNamedCount { get; set; }
        public List<string> Failures { get; } = new();
    }

    /// <summary>
    /// UI-agnostic. Renames each item's physical file to its FullName (extension kept),
    /// in two phases (source -> temp -> target) so chained/swapped names never collide.
    /// </summary>
    public class FilePathRenamer
    {
        private sealed class RenameStep
        {
            public IHasRenamableFilePath Item;
            public string Source;
            public string Target;
            public string Temp;
            public bool MovedToTemp;
        }

        public FileRenameResult RenameFiles(IReadOnlyList<IHasRenamableFilePath> items, IProgress<int> progress = null)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));

            var result = new FileRenameResult();
            var plan = new List<RenameStep>();
            int processed = 0;

            // Phase 0: build and validate the plan
            foreach (var item in items)
            {
                string source = item.FilePath;
                if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
                {
                    result.Failures.Add($"{item.TargetFileName}: file not found ({source})");
                    progress?.Report(++processed);
                    continue;
                }

                string target = Path.Combine(Path.GetDirectoryName(source)!, item.TargetFileName + Path.GetExtension(source));

                if (string.Equals(source, target, StringComparison.Ordinal))
                {
                    result.AlreadyNamedCount++;
                    progress?.Report(++processed);
                    continue;
                }

                plan.Add(new RenameStep { Item = item, Source = source, Target = target });
            }

            // Reject duplicate targets inside the batch, and targets occupied by files that are not part of the batch
            var sources = new HashSet<string>(plan.Select(p => p.Source), StringComparer.OrdinalIgnoreCase);
            var duplicateTargets = plan.GroupBy(p => p.Target, StringComparer.OrdinalIgnoreCase)
                                       .Where(g => g.Count() > 1)
                                       .Select(g => g.Key)
                                       .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var step in plan.ToList())
            {
                string reason = duplicateTargets.Contains(step.Target) ? "another item has the same target name"
                              : File.Exists(step.Target) && !sources.Contains(step.Target) ? "target file already exists"
                              : null;
                if (reason != null)
                {
                    result.Failures.Add($"{step.Item.TargetFileName}: {reason} ({step.Target})");
                    plan.Remove(step);
                    progress?.Report(++processed);
                }
            }

            // Phase 1: source -> unique temp name in the same folder
            foreach (var step in plan)
            {
                step.Temp = step.Source + ".renaming-" + Guid.NewGuid().ToString("N");
                try { File.Move(step.Source, step.Temp); step.MovedToTemp = true; }
                catch (Exception ex) { result.Failures.Add($"{step.Item.TargetFileName}: {ex.Message}"); }
            }

            // Phase 2: temp -> final target (roll back to the original name on failure)
            foreach (var step in plan)
            {
                if (step.MovedToTemp)
                {
                    try
                    {
                        File.Move(step.Temp, step.Target);
                        step.Item.FilePath = step.Target; // update the model only on success
                        result.RenamedCount++;
                    }
                    catch (Exception ex)
                    {
                        result.Failures.Add($"{step.Item.TargetFileName}: {ex.Message}");
                        try { File.Move(step.Temp, step.Source); } catch { /* reported above; temp file left on disk */ }
                    }
                }
                progress?.Report(++processed);
            }

            return result;
        }
    }
}