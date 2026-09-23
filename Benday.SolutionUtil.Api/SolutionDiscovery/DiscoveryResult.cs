namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// Everything one discovery run found.
/// </summary>
public class DiscoveryResult
{
    /// <summary>
    /// Absolute path the search started from.
    /// </summary>
    public string RootDirectory { get; set; } = string.Empty;

    /// <summary>
    /// The solutions that were found, sorted by relative path.
    /// </summary>
    public List<DiscoveredSolution> Solutions { get; } = new();

    /// <summary>
    /// Warnings that aren't tied to one solution.
    /// </summary>
    public List<string> Warnings { get; } = new();

    /// <summary>
    /// Every warning from the run: the ones on this object followed by the ones
    /// recorded against each solution, in solution order.
    /// </summary>
    public List<string> GetAllWarnings()
    {
        var returnValues = new List<string>(Warnings);

        foreach (var solution in Solutions)
        {
            foreach (var warning in solution.Warnings)
            {
                returnValues.Add($"{solution.RelativePath}: {warning}");
            }
        }

        return returnValues;
    }
}
