using Benday.CommandsFramework;
using Benday.CommandsFramework.DataFormatting;
using Benday.SolutionUtil.Api.SolutionDiscovery;

namespace Benday.SolutionUtil.Api;

[Command(Name = Constants.CommandArgumentNameGeneratePipelines,
    Description = "Generate Azure DevOps build YAML for the solutions in a folder tree. Writes build.yml plus a templates/build-solution.yml jobs template. 'single' mode builds one solution -- by default the Everything.slnx that mergesolutions writes -- and 'jobs' mode writes one job per discovered solution. Solutions holding a Web Site project cannot be built this way and are skipped.")]
public class GeneratePipelinesCommand : Command
{
    /// <summary>
    /// Where the YAML goes when nothing else is asked for, relative to the root.
    /// </summary>
    public const string DefaultOutputFolderName = ".pipelines";

    public const string DefaultVmImage = "windows-latest";
    public const string DefaultConfiguration = "Release";

    /// <summary>
    /// What the single artifact is called in single mode.
    /// </summary>
    public const string SingleModeArtifactName = "build";

    public const string ModeNameSingle = "single";
    public const string ModeNameJobs = "jobs";

    public GeneratePipelinesCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider) :
        base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddString(Constants.ArgumentNameRootDirectory)
            .AsNotRequired()
            .WithDescription("Repository root. Defaults to the current directory.")
            .WithDefaultValue(Directory.GetCurrentDirectory());

        args.AddString(Constants.ArgumentNameMode)
            .AsNotRequired()
            .WithDescription($"'{ModeNameSingle}' for one job that builds one solution, '{ModeNameJobs}' for one job per discovered solution. Defaults to '{ModeNameSingle}'.")
            .WithDefaultValue(ModeNameSingle);

        args.AddString(Constants.ArgumentNameSolution)
            .AsNotRequired()
            .WithDescription($"Solution to build in '{ModeNameSingle}' mode. Defaults to {MergeSolutionsCommand.DefaultSolutionName}.slnx at the root, which is what mergesolutions writes.");

        args.AddString(Constants.ArgumentNameOutput)
            .AsNotRequired()
            .WithDescription($"Folder to write the YAML to. Defaults to '{DefaultOutputFolderName}' under the root.");

        args.AddString(Constants.ArgumentNameVmImage)
            .AsNotRequired()
            .WithDescription($"Hosted agent image. Defaults to '{DefaultVmImage}'.")
            .WithDefaultValue(DefaultVmImage);

        args.AddString(Constants.ArgumentNameConfiguration)
            .AsNotRequired()
            .WithDescription($"Build configuration. Defaults to '{DefaultConfiguration}'.")
            .WithDefaultValue(DefaultConfiguration);

        args.AddBoolean(Constants.ArgumentNamePreview)
            .AsNotRequired()
            .AllowEmptyValue()
            .WithDescription("Print each file's path and content without writing anything.");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        var rootDirectory = Arguments.GetStringValue(Constants.ArgumentNameRootDirectory);

        if (Directory.Exists(rootDirectory) == false)
        {
            throw new KnownException($"Root directory does not exist. '{rootDirectory}'");
        }

        var root = Path.GetFullPath(rootDirectory);

        var mode = GetMode();
        var configuration = Arguments.GetStringValue(Constants.ArgumentNameConfiguration);
        var vmImage = Arguments.GetStringValue(Constants.ArgumentNameVmImage);
        var preview = Arguments.GetBooleanValue(Constants.ArgumentNamePreview);

        var outputDirectory = Arguments.HasValue(Constants.ArgumentNameOutput) == true
            ? Path.GetFullPath(Arguments.GetStringValue(Constants.ArgumentNameOutput))
            : Path.Combine(root, DefaultOutputFolderName);

        var warnings = new List<string>();
        var skippedSolutions = new List<string>();

        var jobs = mode == PipelineMode.Single
            ? GetJobsForSingleMode(root)
            : GetJobsForJobsMode(root, warnings, skippedSolutions, cancellationToken);

        if (jobs.Count == 0)
        {
            throw new KnownException(
                "There is nothing to build. Every solution that was found holds a Web Site project.");
        }

        var generator = new PipelineGenerator();

        var files = generator.Generate(jobs, configuration, vmImage);

        var written = new List<string>();
        var skippedFiles = new List<string>();

        foreach (var file in files)
        {
            var path = Path.Combine(outputDirectory, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));

            if (preview == true)
            {
                WriteLine($"--- {path} ---");
                WriteLine(file.Contents);

                continue;
            }

            if (WasGeneratedByThisCommand(path) == false)
            {
                skippedFiles.Add(path);
                warnings.Add(
                    $"'{path}' was not generated by this command, so it was left alone. " +
                    $"Move it aside if you want a new one.");

                continue;
            }

            var directory = Path.GetDirectoryName(path);

            if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, file.Contents);

            written.Add(path);
        }

        WriteSummary(mode, jobs, written, skippedFiles, skippedSolutions, warnings, preview);

        return Task.CompletedTask;
    }

    private PipelineMode GetMode()
    {
        var value = Arguments.GetStringValue(Constants.ArgumentNameMode);

        if (string.Equals(value, ModeNameSingle, StringComparison.OrdinalIgnoreCase) == true)
        {
            return PipelineMode.Single;
        }

        if (string.Equals(value, ModeNameJobs, StringComparison.OrdinalIgnoreCase) == true)
        {
            return PipelineMode.Jobs;
        }

        throw new KnownException(
            $"Invalid mode '{value}'. Valid values are '{ModeNameSingle}' and '{ModeNameJobs}'.");
    }

    private List<PipelineJob> GetJobsForSingleMode(string root)
    {
        var solutionPath = ResolveSingleModeSolutionPath(root);

        var parsed = new SolutionFileParser().Parse(solutionPath);

        var webSiteProjects = parsed.Projects
            .Where(x => x.Kind == ProjectKind.WebSite)
            .ToList();

        if (webSiteProjects.Count > 0)
        {
            throw new KnownException(
                $"'{DirectoryWalker.GetRelativePath(root, solutionPath)}' holds " +
                $"{webSiteProjects.Count} Web Site project(s), which no build agent can build: " +
                $"{string.Join(", ", webSiteProjects.Select(x => $"'{x.Name}'"))}. " +
                $"Convert them to web application projects or build a solution that leaves them out.");
        }

        return new List<PipelineJob>()
        {
            PipelineGenerator.CreateJob(
                DirectoryWalker.GetRelativePath(root, solutionPath),
                SingleModeArtifactName,
                string.Empty,
                parsed.Projects)
        };
    }

    private string ResolveSingleModeSolutionPath(string root)
    {
        if (Arguments.HasValue(Constants.ArgumentNameSolution) == true)
        {
            var value = Arguments.GetStringValue(Constants.ArgumentNameSolution);

            var path = Path.IsPathRooted(value) == true
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(root, value));

            if (File.Exists(path) == false)
            {
                throw new KnownException($"Solution does not exist. '{path}'");
            }

            return path;
        }

        var merged = Path.Combine(root, $"{MergeSolutionsCommand.DefaultSolutionName}.slnx");

        if (File.Exists(merged) == false)
        {
            throw new KnownException(
                $"There is no '{MergeSolutionsCommand.DefaultSolutionName}.slnx' at '{root}' and " +
                $"no --{Constants.ArgumentNameSolution} was given. Run " +
                $"'{Constants.ExeName} {Constants.CommandArgumentNameMergeSolutions}' first, or " +
                $"name a solution with --{Constants.ArgumentNameSolution}.");
        }

        return merged;
    }

    private static List<PipelineJob> GetJobsForJobsMode(
        string root,
        List<string> warnings,
        List<string> skippedSolutions,
        CancellationToken cancellationToken)
    {
        var discovery = new SolutionDiscoverer().Discover(
            root, MergeSolutionsCommand.DefaultSolutionName, cancellationToken);

        if (discovery.Solutions.Count == 0)
        {
            throw new KnownException($"No solutions found under '{root}'.");
        }

        warnings.AddRange(discovery.GetAllWarnings());

        var returnValues = new List<PipelineJob>();

        foreach (var solution in discovery.Solutions)
        {
            if (solution.HasWebSiteProjects == true)
            {
                skippedSolutions.Add(solution.RelativePath);

                continue;
            }

            returnValues.Add(PipelineGenerator.CreateJob(
                solution.RelativePath,
                solution.ComponentName,
                solution.ComponentFolder,
                solution.Projects));
        }

        return returnValues;
    }

    /// <summary>
    /// True when the file isn't there yet, or when it starts with the marker
    /// line this command writes.  Anything else is somebody's own file.
    /// </summary>
    internal static bool WasGeneratedByThisCommand(string path)
    {
        if (File.Exists(path) == false)
        {
            return true;
        }

        try
        {
            using var reader = new StreamReader(path);

            var firstLine = reader.ReadLine();

            return string.Equals(
                firstLine?.TrimEnd(), PipelineGenerator.MarkerLine, StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void WriteSummary(
        PipelineMode mode,
        List<PipelineJob> jobs,
        List<string> written,
        List<string> skippedFiles,
        List<string> skippedSolutions,
        List<string> warnings,
        bool preview)
    {
        WriteLine();

        var table = new TableFormatter();

        table.AddColumn("solution");
        table.AddColumn("artifact");
        table.AddColumn("build-mode");
        table.AddColumn("reason");

        foreach (var job in jobs)
        {
            table.AddData(new[]
            {
                job.SolutionPath,
                job.ArtifactName,
                job.BuildMode == PipelineBuildMode.MsBuild ? "msbuild" : "dotnet",
                job.BuildModeReason
            });
        }

        WriteLine(table.FormatTable());

        WriteLine();
        WriteLine("Summary:");
        WriteLine($"  mode                 : {(mode == PipelineMode.Single ? ModeNameSingle : ModeNameJobs)}");
        WriteLine($"  solutions covered    : {jobs.Count}");
        WriteLine($"  files written        : {(preview == true ? 0 : written.Count)}");
        WriteLine($"  files skipped        : {skippedFiles.Count}");
        WriteLine($"  solutions skipped    : {skippedSolutions.Count}");
        WriteLine($"  warnings             : {warnings.Count}");

        if (preview == true)
        {
            WriteLine();
            WriteLine("[PREVIEW] Nothing was written.");
        }

        foreach (var path in written)
        {
            WriteLine($"  wrote {path}");
        }

        if (skippedSolutions.Count > 0)
        {
            WriteLine();
            WriteLine("Solutions skipped because they hold a Web Site project:");

            foreach (var path in skippedSolutions)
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
