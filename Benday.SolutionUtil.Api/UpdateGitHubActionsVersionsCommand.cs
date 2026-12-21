using System.Net;
using System.Net.Http.Headers;

using Benday.CommandsFramework;

using Benday.SolutionUtil.Api.GitHubActions;

namespace Benday.SolutionUtil.Api;

[Command(Name = Constants.CommandArgumentNameUpdateGitHubActionsVersions,
    Description = "Reads a GitHub Actions YAML file and updates the action versions to latest. Set GITHUB_TOKEN or GH_TOKEN to avoid GitHub's anonymous API rate limit.")]
public class UpdateGitHubActionsVersionsCommand : Command
{
    public UpdateGitHubActionsVersionsCommand(
        CommandExecutionInfo info, ITextOutputProvider outputProvider) :
        base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();
        args.AddFile(Constants.ArgumentNameFilename)
            .AsNotRequired()
            .FromPositionalArgument(1)
            .WithDescription("Name of the GitHub Actions YAML file to update.");

        return args;
    }

    protected override async Task OnExecute(CancellationToken cancellationToken)
    {
        string filename;

        if (Arguments.HasValue(Constants.ArgumentNameFilename))
        {
            filename = Arguments.GetPathToFile(Constants.ArgumentNameFilename);

            if (!File.Exists(filename))
            {
                throw new KnownException($"File '{filename}' does not exist.");
            }
        }
        else
        {
            filename = FindYamlFile();
        }

        WriteLine($"Updating GitHub Actions versions in '{filename}'...");

        var yaml = await File.ReadAllTextAsync(filename, cancellationToken);

        using var httpClient = new HttpClient();

        // could you add the required browser strings to the http client so that GitHub doesn't reject the requests?
        // httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/58.0.3029.110 Safari/537.36");
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("slnutil");

        // Anonymous calls to the GitHub API are limited to 60 an hour, and each
        // action takes two. With a token the limit is 5,000 an hour.
        var token = GetGitHubToken();

        if (token != null)
        {
            httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        var infoProvider = new DefaultGitHubActionsInfoProvider(httpClient);
        var parser = new GitHubActionsParser(yaml, infoProvider);

        string updatedYaml;

        try
        {
            updatedYaml = await parser.UpdateYamlAsync(_OutputProvider);
        }
        catch (HttpRequestException ex) when (
            ex.StatusCode == HttpStatusCode.Forbidden ||
            ex.StatusCode == HttpStatusCode.TooManyRequests)
        {
            if (token == null)
            {
                throw new KnownException(
                    "GitHub refused the request, most likely because the anonymous API rate limit " +
                    "(60 requests an hour) is used up. Set the GITHUB_TOKEN or GH_TOKEN environment " +
                    "variable to a GitHub token and run the command again. No changes were made to the file.");
            }

            throw new KnownException(
                $"GitHub refused the request ({(int)ex.StatusCode!}). Check that the token in GITHUB_TOKEN or " +
                "GH_TOKEN is valid and has not hit its rate limit. No changes were made to the file.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new KnownException(
                "GitHub rejected the token in GITHUB_TOKEN or GH_TOKEN. No changes were made to the file.");
        }

        await File.WriteAllTextAsync(filename, updatedYaml, cancellationToken);

        WriteLine("Done.");
    }

    /// <summary>
    /// Gets a GitHub token from the GITHUB_TOKEN or GH_TOKEN environment variable.
    /// </summary>
    /// <returns>The token, or null if neither variable has a value.</returns>
    public static string? GetGitHubToken()
    {
        foreach (var name in new[] { "GITHUB_TOKEN", "GH_TOKEN" })
        {
            var value = Environment.GetEnvironmentVariable(name);

            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private string FindYamlFile()
    {
        var yamlFiles = Directory.GetFiles(Environment.CurrentDirectory, "*.yaml");
        var ymlFiles = Directory.GetFiles(Environment.CurrentDirectory, "*.yml");

        var allFiles = yamlFiles.Concat(ymlFiles).ToArray();

        if (allFiles.Length == 0)
        {
            throw new KnownException(
                "No YAML files (*.yaml or *.yml) found in the current directory.");
        }

        if (allFiles.Length == 1)
        {
            return allFiles[0];
        }

        var fileNames = string.Join(Environment.NewLine, allFiles.Select(f => Path.GetFileName(f)));

        throw new KnownException(
            $"Multiple YAML files found in the current directory. Please specify a filename:{Environment.NewLine}{fileNames}");
    }
}
