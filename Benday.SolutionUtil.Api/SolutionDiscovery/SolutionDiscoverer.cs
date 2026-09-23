namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// Finds every solution under a folder and works out which component each one
/// belongs to.  Shared by survey, mergesolutions and generatepipelines.
/// </summary>
public class SolutionDiscoverer
{
    /// <summary>
    /// Folders that never hold a solution worth building.
    /// </summary>
    public static readonly string[] SkipFolderNames = new[]
    {
        ".git", ".vs", "node_modules", "bin", "obj", "packages", "TestResults"
    };

    /// <summary>
    /// Folder names that say nothing about which component a solution belongs
    /// to, so the search for a component name walks straight past them.
    /// </summary>
    public static readonly string[] NonComponentFolderNames = new[]
    {
        "sln", "src", "lib", "app", "web", "solution", "solutions"
    };

    private readonly SolutionFileParser _Parser = new();

    /// <summary>
    /// Walks the tree and reads every solution it finds.
    /// </summary>
    /// <param name="rootDirectory">Folder to search.</param>
    /// <param name="outputSolutionName">Name, without extension, of the solution
    /// this tool writes at the root.  A file of that name is skipped so that a
    /// second run doesn't merge the output of the first one back into itself.
    /// </param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    public DiscoveryResult Discover(
        string rootDirectory,
        string? outputSolutionName = null,
        CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(rootDirectory);

        var returnValue = new DiscoveryResult()
        {
            RootDirectory = root
        };

        var solutionPaths = FindSolutionFiles(root, outputSolutionName, returnValue, cancellationToken);

        // a component name is handed out on a first-come-first-served basis, so
        // the order has to be the same on every run
        solutionPaths.Sort(
            (x, y) => string.CompareOrdinal(
                DirectoryWalker.GetRelativePath(root, x),
                DirectoryWalker.GetRelativePath(root, y)));

        var usedComponentNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var solutionPath in solutionPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            returnValue.Solutions.Add(
                CreateSolution(root, solutionPath, usedComponentNames));
        }

        return returnValue;
    }

    private List<string> FindSolutionFiles(
        string root,
        string? outputSolutionName,
        DiscoveryResult result,
        CancellationToken cancellationToken)
    {
        var returnValues = new List<string>();

        var directories = DirectoryWalker.GetDirectories(
            root,
            SkipFolderNames,
            (path, ex) => result.Warnings.Add(
                $"Could not read folder '{DirectoryWalker.GetRelativePath(root, path)}'. {ex.Message}"),
            cancellationToken);

        foreach (var directory in directories)
        {
            string[] files;

            try
            {
                files = Directory.GetFiles(directory);
            }
            catch (Exception ex)
            {
                result.Warnings.Add(
                    $"Could not read folder '{DirectoryWalker.GetRelativePath(root, directory)}'. {ex.Message}");

                continue;
            }

            var solutionsInFolder = files
                .Where(x => IsSolutionFile(x) == true)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();

            var isRoot = string.Equals(
                Path.GetFullPath(directory), root, StringComparison.OrdinalIgnoreCase);

            foreach (var file in solutionsInFolder)
            {
                if (isRoot == true &&
                    string.IsNullOrEmpty(outputSolutionName) == false &&
                    string.Equals(
                        Path.GetFileName(file),
                        $"{outputSolutionName}.slnx",
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    // this is our own output from a previous run
                    continue;
                }

                // when a folder holds Foo.sln and Foo.slnx, the .slnx wins
                if (string.Equals(
                    Path.GetExtension(file), ".sln", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var slnx = Path.ChangeExtension(file, ".slnx");

                    if (solutionsInFolder.Any(
                        x => string.Equals(x, slnx, StringComparison.OrdinalIgnoreCase)) == true)
                    {
                        result.Warnings.Add(
                            $"'{DirectoryWalker.GetRelativePath(root, file)}' was skipped because " +
                            $"'{Path.GetFileName(slnx)}' is in the same folder.");

                        continue;
                    }
                }

                returnValues.Add(file);
            }
        }

        return returnValues;
    }

    private static bool IsSolutionFile(string path)
    {
        var extension = Path.GetExtension(path);

        return string.Equals(extension, ".sln", StringComparison.OrdinalIgnoreCase) == true ||
            string.Equals(extension, ".slnx", StringComparison.OrdinalIgnoreCase) == true;
    }

    private DiscoveredSolution CreateSolution(
        string root, string solutionPath, HashSet<string> usedComponentNames)
    {
        var returnValue = new DiscoveredSolution()
        {
            SolutionPath = solutionPath,
            RelativePath = DirectoryWalker.GetRelativePath(root, solutionPath)
        };

        var componentFolder = GetComponentFolder(root, solutionPath);

        returnValue.ComponentFolder = componentFolder == null
            ? string.Empty
            : DirectoryWalker.GetRelativePath(root, componentFolder);

        var componentName = componentFolder == null
            ? Path.GetFileNameWithoutExtension(solutionPath)
            : Path.GetFileName(componentFolder);

        returnValue.ComponentName = MakeUnique(
            componentName, componentFolder, root, usedComponentNames, returnValue);

        var parsed = _Parser.Parse(solutionPath);

        foreach (var warning in parsed.Warnings)
        {
            returnValue.Warnings.Add(warning);
        }

        foreach (var project in parsed.Projects)
        {
            project.RelativePath = DirectoryWalker.GetRelativePath(root, project.ProjectPath);

            if (project.Exists == false)
            {
                returnValue.Warnings.Add(
                    $"Project '{project.Name}' is not on disk. '{project.RelativePath}'");
            }

            returnValue.Projects.Add(project);
        }

        return returnValue;
    }

    /// <summary>
    /// The nearest ancestor folder of the solution file whose name says
    /// something about which component it is.  Null when there isn't one,
    /// which is the case for a solution sitting at the root.
    /// </summary>
    private static string? GetComponentFolder(string root, string solutionPath)
    {
        var current = Path.GetDirectoryName(Path.GetFullPath(solutionPath));

        var rootFullPath = Path.GetFullPath(root).TrimEnd(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        while (string.IsNullOrEmpty(current) == false)
        {
            var trimmed = current.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(trimmed, rootFullPath, StringComparison.OrdinalIgnoreCase) == true)
            {
                return null;
            }

            var name = Path.GetFileName(trimmed);

            if (string.IsNullOrEmpty(name) == true)
            {
                return null;
            }

            if (NonComponentFolderNames.Contains(name, StringComparer.OrdinalIgnoreCase) == false)
            {
                return trimmed;
            }

            current = Path.GetDirectoryName(trimmed);
        }

        return null;
    }

    private static string MakeUnique(
        string componentName,
        string? componentFolder,
        string root,
        HashSet<string> usedComponentNames,
        DiscoveredSolution solution)
    {
        if (usedComponentNames.Add(componentName) == true)
        {
            return componentName;
        }

        var candidate = componentName;

        var parentName = GetParentFolderName(root, componentFolder);

        if (string.IsNullOrEmpty(parentName) == false)
        {
            candidate = $"{componentName}-{parentName}";
        }

        var suffix = 2;

        while (usedComponentNames.Add(candidate) == false)
        {
            candidate = $"{componentName}-{suffix}";

            suffix++;
        }

        solution.Warnings.Add(
            $"Component name '{componentName}' was already taken, so this solution " +
            $"is called '{candidate}'.");

        return candidate;
    }

    private static string? GetParentFolderName(string root, string? componentFolder)
    {
        if (string.IsNullOrEmpty(componentFolder) == true)
        {
            return null;
        }

        var parent = Path.GetDirectoryName(componentFolder);

        if (string.IsNullOrEmpty(parent) == true)
        {
            return null;
        }

        var rootFullPath = Path.GetFullPath(root).TrimEnd(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.Equals(parent, rootFullPath, StringComparison.OrdinalIgnoreCase) == true)
        {
            return null;
        }

        return Path.GetFileName(parent);
    }
}
