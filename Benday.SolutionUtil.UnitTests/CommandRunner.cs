using Benday.CommandsFramework;

namespace Benday.SolutionUtil.UnitTests;

/// <summary>
/// Runs a command the way the console UI would, and hands back what it wrote.
/// </summary>
public static class CommandRunner
{
    /// <summary>
    /// Runs a command to completion.
    /// </summary>
    /// <typeparam name="T">The command to run.</typeparam>
    /// <param name="commandName">The command's name on the command line.</param>
    /// <param name="arguments">Argument values, keyed by argument name.</param>
    /// <returns>Everything the command wrote.</returns>
    public static async Task<string> RunAsync<T>(
        string commandName, Dictionary<string, string> arguments) where T : Command
    {
        var (output, result) = await RunAndGetResultAsync<T>(commandName, arguments);

        if (result.IsSuccess == false)
        {
            throw new InvalidOperationException(
                $"Command '{commandName}' did not succeed. {output}");
        }

        return output;
    }

    /// <summary>
    /// Runs a command and hands back both what it wrote and how it ended, for a
    /// test that is expecting a failure.
    /// </summary>
    public static async Task<(string Output, CommandResult Result)> RunAndGetResultAsync<T>(
        string commandName, Dictionary<string, string> arguments) where T : Command
    {
        var outputProvider = new StringBuilderTextOutputProvider();

        var info = new CommandExecutionInfo()
        {
            Request = new CommandCallRequest(commandName, arguments)
        };

        var command = (T)Activator.CreateInstance(typeof(T), info, outputProvider)!;

        using (command)
        {
            var result = await command.ExecuteAsync(CancellationToken.None);

            return (outputProvider.GetOutput(), result);
        }
    }
}
