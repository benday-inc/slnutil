namespace Benday.SolutionUtil.Api.SolutionDiscovery;

/// <summary>
/// Walks a directory tree once, skipping the folders it is told to skip.
/// </summary>
/// <remarks>
/// Directory.GetFiles() with SearchOption.AllDirectories cannot skip a subtree,
/// which matters a lot here: a repo carrying checked-in packages and build
/// output has far more files under the folders we don't care about than under
/// the ones we do.  Walking by hand also means one unreadable folder doesn't
/// take down the whole enumeration.
/// </remarks>
public static class DirectoryWalker
{
    /// <summary>
    /// Returns every directory in the tree, the root included, skipping any
    /// folder whose name is in <paramref name="skipFolderNames"/> along with
    /// everything under it.  Parents come before their children.
    /// </summary>
    /// <param name="rootDirectory">Directory to start from.</param>
    /// <param name="skipFolderNames">Folder names to skip, matched without
    /// regard to case.</param>
    /// <param name="onError">Called for a folder that could not be read.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    public static IEnumerable<string> GetDirectories(
        string rootDirectory,
        IEnumerable<string> skipFolderNames,
        Action<string, Exception>? onError = null,
        CancellationToken cancellationToken = default)
    {
        var skips = new HashSet<string>(skipFolderNames, StringComparer.OrdinalIgnoreCase);

        var pending = new Stack<string>();

        pending.Push(rootDirectory);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var current = pending.Pop();

            yield return current;

            string[] children;

            try
            {
                children = Directory.GetDirectories(current);
            }
            catch (Exception ex)
            {
                onError?.Invoke(current, ex);

                continue;
            }

            // reverse so that the stack hands them back in alphabetical order
            Array.Sort(children, StringComparer.Ordinal);

            for (var i = children.Length - 1; i >= 0; i--)
            {
                var name = Path.GetFileName(children[i]);

                if (skips.Contains(name) == true)
                {
                    continue;
                }

                pending.Push(children[i]);
            }
        }
    }

    /// <summary>
    /// Path of <paramref name="path"/> relative to <paramref name="rootDirectory"/>,
    /// with forward slashes so that the output looks the same on every platform.
    /// </summary>
    public static string GetRelativePath(string rootDirectory, string path)
    {
        var relative = Path.GetRelativePath(rootDirectory, path);

        if (relative == ".")
        {
            return string.Empty;
        }

        return relative.Replace('\\', '/');
    }
}
