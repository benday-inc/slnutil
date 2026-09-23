using System.Text;

namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// Turns everything discovery found into one .slnx that references every
/// project exactly once, plus the optional per-component solution filters.
/// </summary>
/// <remarks>
/// The output is written with a StringBuilder rather than an XML or JSON
/// writer so that it is byte-stable: a run that changes nothing produces a file
/// identical to the last one, which is what makes re-running this safe to do
/// on every migration pass.
/// </remarks>
public class SolutionMerger
{
    /// <summary>
    /// Generated files use LF regardless of platform so that the same tree
    /// produces the same bytes whoever runs the command.
    /// </summary>
    public const string NewLine = "\n";

    /// <summary>
    /// Works out which project belongs to which component.
    /// </summary>
    public MergeResult Merge(DiscoveryResult discovery)
    {
        var returnValue = new MergeResult()
        {
            SolutionCount = discovery.Solutions.Count
        };

        // project relative path (compared without regard to case) -> the
        // components that reference it
        var componentsByProject = new Dictionary<string, SortedSet<string>>(
            StringComparer.OrdinalIgnoreCase);

        // keeps the spelling from the first solution that named the project
        var pathsByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var solution in discovery.Solutions)
        {
            foreach (var project in solution.Projects)
            {
                if (project.Kind == ProjectKind.WebSite)
                {
                    if (excluded.Add(project.RelativePath) == true)
                    {
                        returnValue.ExcludedWebSiteProjects.Add(project.RelativePath);
                        returnValue.Warnings.Add(
                            $"Web Site project '{project.Name}' was left out. The .slnx format " +
                            $"cannot reference one. '{project.RelativePath}'");
                    }

                    continue;
                }

                if (project.Exists == false)
                {
                    if (missing.Add(project.RelativePath) == true)
                    {
                        returnValue.MissingProjects.Add(project.RelativePath);
                        returnValue.Warnings.Add(
                            $"Project '{project.Name}' was left out because it is not on disk. " +
                            $"'{project.RelativePath}'");
                    }

                    continue;
                }

                if (componentsByProject.TryGetValue(project.RelativePath, out var components) == false)
                {
                    components = new SortedSet<string>(StringComparer.Ordinal);

                    componentsByProject.Add(project.RelativePath, components);
                    pathsByKey.Add(project.RelativePath, project.RelativePath);
                }

                components.Add(solution.ComponentName);
            }
        }

        var byComponent = new SortedDictionary<string, MergedComponent>(StringComparer.Ordinal);

        foreach (var entry in componentsByProject.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var componentName = entry.Value.First();

            if (entry.Value.Count > 1)
            {
                var others = entry.Value.Skip(1);

                returnValue.Warnings.Add(
                    $"'{pathsByKey[entry.Key]}' is referenced by more than one component. " +
                    $"It is filed under '{componentName}'; also referenced by " +
                    $"{string.Join(", ", others.Select(x => $"'{x}'"))}.");
            }

            if (byComponent.TryGetValue(componentName, out var component) == false)
            {
                component = new MergedComponent(componentName);

                byComponent.Add(componentName, component);
            }

            component.ProjectPaths.Add(pathsByKey[entry.Key]);
        }

        foreach (var component in byComponent.Values)
        {
            component.ProjectPaths.Sort(StringComparer.Ordinal);

            returnValue.Components.Add(component);
        }

        returnValue.ExcludedWebSiteProjects.Sort(StringComparer.Ordinal);
        returnValue.MissingProjects.Sort(StringComparer.Ordinal);

        return returnValue;
    }

    /// <summary>
    /// The .slnx file.  No configurations or platforms: the defaults do the
    /// right thing and anything written here would go stale.
    /// </summary>
    public string GetSolutionFileContents(MergeResult result)
    {
        var builder = new StringBuilder();

        builder.Append("<Solution>").Append(NewLine);

        foreach (var component in result.Components)
        {
            builder.Append("  <Folder Name=\"/")
                .Append(XmlEscape(component.Name))
                .Append("/\">")
                .Append(NewLine);

            foreach (var path in component.ProjectPaths)
            {
                builder.Append("    <Project Path=\"")
                    .Append(XmlEscape(path))
                    .Append("\" />")
                    .Append(NewLine);
            }

            builder.Append("  </Folder>").Append(NewLine);
        }

        builder.Append("</Solution>").Append(NewLine);

        return builder.ToString();
    }

    /// <summary>
    /// A solution filter naming just one component's projects.
    /// </summary>
    /// <param name="solutionFileName">File name of the merged solution, which
    /// sits next to the filter.</param>
    /// <param name="component">The component to write a filter for.</param>
    public string GetFilterFileContents(string solutionFileName, MergedComponent component)
    {
        var builder = new StringBuilder();

        builder.Append("{").Append(NewLine);
        builder.Append("  \"solution\": {").Append(NewLine);
        builder.Append("    \"path\": \"").Append(JsonEscape(solutionFileName)).Append("\",").Append(NewLine);
        builder.Append("    \"projects\": [").Append(NewLine);

        for (var index = 0; index < component.ProjectPaths.Count; index++)
        {
            builder.Append("      \"")
                .Append(JsonEscape(component.ProjectPaths[index]))
                .Append('"');

            if (index < component.ProjectPaths.Count - 1)
            {
                builder.Append(',');
            }

            builder.Append(NewLine);
        }

        builder.Append("    ]").Append(NewLine);
        builder.Append("  }").Append(NewLine);
        builder.Append("}").Append(NewLine);

        return builder.ToString();
    }

    /// <summary>
    /// The file name of the filter for one component.
    /// </summary>
    public static string GetFilterFileName(string solutionName, string componentName)
    {
        return $"{solutionName}.{componentName}.slnf";
    }

    private static string XmlEscape(string value)
    {
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }

    private static string JsonEscape(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"");
    }
}
