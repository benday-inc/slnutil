namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// What one survey run found.
/// </summary>
public class SurveyResult
{
    /// <summary>
    /// Absolute path the survey started from.
    /// </summary>
    public string RootDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Every hit, sorted by kind and then by path.
    /// </summary>
    public List<SurveyHit> Hits { get; } = new();

    /// <summary>
    /// How many files were looked at.
    /// </summary>
    public int FilesScanned { get; set; }

    /// <summary>
    /// Folders and files that could not be read.
    /// </summary>
    public List<string> Warnings { get; } = new();

    /// <summary>
    /// A count per kind, biggest first, then by kind name so that two runs over
    /// the same tree print the same thing.
    /// </summary>
    public List<KeyValuePair<string, int>> GetCountsByKind()
    {
        return Hits
            .GroupBy(x => x.Kind)
            .Select(x => new KeyValuePair<string, int>(x.Key, x.Count()))
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key, StringComparer.Ordinal)
            .ToList();
    }
}
