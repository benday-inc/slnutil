using Benday.CommandsFramework;
using Benday.SolutionUtil.Api.SolutionDiscovery;

namespace Benday.SolutionUtil.Api;

[Command(Name = Constants.CommandArgumentNameMergeSolutions,
    Description = "Find every solution in a folder tree and write one .slnx that references every project, so that MSBuild builds one project graph instead of running N solutions one after another. Each solution's projects go into a solution folder named after its component. Web Site projects are left out: the .slnx format cannot reference one.")]
public class MergeSolutionsCommand : Command
{
    /// <summary>
    /// The name of the merged solution when nothing else is asked for.
    /// </summary>
    public const string DefaultSolutionName = "Everything";

    public MergeSolutionsCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider) :
        base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddString(Constants.ArgumentNameRootDirectory)
            .AsNotRequired()
            .WithDescription("Folder to search. The merged solution is written here. Defaults to the current directory.")
            .WithDefaultValue(Directory.GetCurrentDirectory());

        args.AddString(Constants.ArgumentNameName)
            .AsNotRequired()
            .WithDescription($"Name of the merged solution, without the extension. Defaults to '{DefaultSolutionName}'.")
            .WithDefaultValue(DefaultSolutionName);

        args.AddBoolean(Constants.ArgumentNameFilters)
            .AsNotRequired()
            .AllowEmptyValue()
            .WithDescription("Also write one .slnf solution filter per component next to the merged solution. A .slnf that points at a .slnx needs .NET SDK 9.0.200 or later: 'dotnet build' on the .NET 8 SDK rejects the .slnx with MSB5010. Check that your version of Visual Studio opens one before relying on them there.");

        args.AddBoolean(Constants.ArgumentNamePreview)
            .AsNotRequired()
            .AllowEmptyValue()
            .WithDescription("Print what would be written without writing anything.");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        var rootDirectory = Arguments.GetStringValue(Constants.ArgumentNameRootDirectory);

        if (Directory.Exists(rootDirectory) == false)
        {
            throw new KnownException($"Root directory for search does not exist. '{rootDirectory}'");
        }

        var solutionName = Arguments.GetStringValue(Constants.ArgumentNameName);

        if (string.IsNullOrWhiteSpace(solutionName) == true)
        {
            solutionName = DefaultSolutionName;
        }

        var writeFilters = Arguments.GetBooleanValue(Constants.ArgumentNameFilters);
        var preview = Arguments.GetBooleanValue(Constants.ArgumentNamePreview);

        var discovery = new SolutionDiscoverer().Discover(
            rootDirectory, solutionName, cancellationToken);

        if (discovery.Solutions.Count == 0)
        {
            throw new KnownException($"No solutions found under '{rootDirectory}'.");
        }

        var merger = new SolutionMerger();

        var result = merger.Merge(discovery);

        var solutionFileName = $"{solutionName}.slnx";
        var solutionPath = Path.Combine(Path.GetFullPath(rootDirectory), solutionFileName);

        WriteComponentTable(result);

        if (preview == true)
        {
            WriteLine();
            WriteLine($"[PREVIEW] Would write {solutionPath}");

            if (writeFilters == true)
            {
                foreach (var component in result.Components)
                {
                    WriteLine($"[PREVIEW] Would write {Path.Combine(
                        Path.GetFullPath(rootDirectory),
                        SolutionMerger.GetFilterFileName(solutionName, component.Name))}");
                }
            }
        }
        else
        {
            File.WriteAllText(solutionPath, merger.GetSolutionFileContents(result));

            WriteLine();
            WriteLine($"Wrote {solutionPath}");

            if (writeFilters == true)
            {
                foreach (var component in result.Components)
                {
                    var filterPath = Path.Combine(
                        Path.GetFullPath(rootDirectory),
                        SolutionMerger.GetFilterFileName(solutionName, component.Name));

                    File.WriteAllText(
                        filterPath, merger.GetFilterFileContents(solutionFileName, component));

                    WriteLine($"Wrote {filterPath}");
                }
            }
        }

        WriteSummary(discovery, result);

        return Task.CompletedTask;
    }

    private void WriteComponentTable(MergeResult result)
    {
        WriteLine("Components:");

        foreach (var component in result.Components)
        {
            WriteLine($"  {component.Name} ({component.ProjectPaths.Count} projects)");
        }
    }

    private void WriteSummary(DiscoveryResult discovery, MergeResult result)
    {
        var warnings = new List<string>(discovery.GetAllWarnings());

        warnings.AddRange(result.Warnings);

        WriteLine();
        WriteLine("Summary:");
        WriteLine($"  solutions found      : {result.SolutionCount}");
        WriteLine($"  unique projects      : {result.ProjectCount}");
        WriteLine($"  components           : {result.Components.Count}");
        WriteLine($"  web site projects out: {result.ExcludedWebSiteProjects.Count}");
        WriteLine($"  warnings             : {warnings.Count}");

        if (result.ExcludedWebSiteProjects.Count > 0)
        {
            WriteLine();
            WriteLine("Web Site projects left out:");

            foreach (var path in result.ExcludedWebSiteProjects)
            {
                WriteLine($"  {path}");
            }
        }

        if (warnings.Count > 0)
        {
            WriteLine();
            WriteLine("Warnings:");

            foreach (var warning in warnings)
            {
                WriteLine($"  {warning}");
            }
        }
    }
}
