using Benday.CommandsFramework;
using Benday.CommandsFramework.DataFormatting;
using Benday.SolutionUtil.Api.SolutionDiscovery;

namespace Benday.SolutionUtil.Api;

[Command(Name = Constants.CommandArgumentNameSurvey,
    Description = "Scan a folder tree for the things that hurt during or after a migration out of TFVC: Web Site projects, non-SDK projects, checked-in packages and build output, source control bindings, unbuildable project types, keys and secrets, long paths, case collisions, large files and copied projects. Read-only.")]
public class SurveyCommand : Command
{
    public SurveyCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider) :
        base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddString(Constants.ArgumentNameRootDirectory)
            .AsNotRequired()
            .WithDescription("Folder to scan. Defaults to the current directory.")
            .WithDefaultValue(Directory.GetCurrentDirectory());

        args.AddString(Constants.ArgumentNameOutput)
            .AsNotRequired()
            .WithDescription("Path to write a CSV of every hit to. One row per hit: Kind, Path, Detail.");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        var rootDirectory = Arguments.GetStringValue(Constants.ArgumentNameRootDirectory);

        if (Directory.Exists(rootDirectory) == false)
        {
            throw new KnownException($"Root directory for survey does not exist. '{rootDirectory}'");
        }

        var result = new SurveyScanner().Scan(rootDirectory, cancellationToken);

        WriteSummary(result);

        if (Arguments.HasValue(Constants.ArgumentNameOutput) == true)
        {
            WriteCsv(result, Arguments.GetStringValue(Constants.ArgumentNameOutput));
        }

        return Task.CompletedTask;
    }

    private void WriteSummary(SurveyResult result)
    {
        var counts = result.GetCountsByKind();

        if (counts.Count == 0)
        {
            WriteLine("No findings.");
        }
        else
        {
            var table = new TableFormatter();

            table.AddColumn("kind");
            table.AddColumn("count");

            foreach (var count in counts)
            {
                table.AddData(new[] { count.Key, count.Value.ToString() });
            }

            WriteLine(table.FormatTable());
        }

        WriteLine($"Files scanned: {result.FilesScanned}");

        if (result.Warnings.Count > 0)
        {
            WriteLine();
            WriteLine($"Warnings ({result.Warnings.Count}):");

            foreach (var warning in result.Warnings)
            {
                WriteLine($"  {warning}");
            }
        }
    }

    private void WriteCsv(SurveyResult result, string outputPath)
    {
        var csv = GetCsv(result);

        var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));

        if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, csv);

        WriteLine();
        WriteLine($"Wrote {result.Hits.Count} rows to {outputPath}");
    }

    /// <summary>
    /// The CSV body: one row per hit.
    /// </summary>
    internal static string GetCsv(SurveyResult result)
    {
        var writer = new CsvWriter();

        writer.AddColumn("Kind");
        writer.AddColumn("Path");
        writer.AddColumn("Detail");

        foreach (var hit in result.Hits)
        {
            writer.AddRow(hit.Kind, hit.Path, hit.Detail);
        }

        return writer.ToCsvString();
    }
}
