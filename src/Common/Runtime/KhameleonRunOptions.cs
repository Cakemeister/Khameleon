/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/

using System.CommandLine;
using System.CommandLine.Parsing;

namespace Khameleon.Common.Runtime;

public sealed record KhameleonRunOptions(string? ConfigFileName, int? RunMilliseconds)
{
    public TimeSpan? RunDuration
        => RunMilliseconds is > 0
            ? TimeSpan.FromMilliseconds(RunMilliseconds.Value)
            : null;

    public static KhameleonRunOptions Parse(string[] args, bool allowConfigFile)
    {
        RootCommand command = new("Khameleon process options")
        {
            TreatUnmatchedTokensAsErrors = false
        };

        Option<int?> runMillisecondsOption = new("--runms", ["-runms", "--run-ms"])
        {
            Description = "milliseconds to run before shutting down",
            Arity = ArgumentArity.ZeroOrOne
        };
        command.Add(runMillisecondsOption);

        Option<string?>? configFileOption = null;
        if (allowConfigFile)
        {
            configFileOption = new Option<string?>("--configfile", ["-configfile"])
            {
                Description = "config file name from the config directory",
                Arity = ArgumentArity.ZeroOrOne
            };
            command.Add(configFileOption);
        }

        ParseResult result = command.Parse(args, new ParserConfiguration { EnablePosixBundling = false });
        string? configFileName = configFileOption is null
            ? null
            : NormalizeConfigFileName(result.GetValue(configFileOption));
        int? runMilliseconds = result.GetValue(runMillisecondsOption);

        return new KhameleonRunOptions(
            configFileName,
            runMilliseconds.HasValue ? Math.Max(0, runMilliseconds.Value) : null);
    }

    private static string? NormalizeConfigFileName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string fileName = Path.GetFileName(value.Trim().Trim('"'));
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(Path.GetExtension(fileName))
            ? fileName + ".kfg"
            : fileName;
    }
}
