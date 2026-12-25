// -----------------------------------------------------------------------
// <copyright file="DotEnvFile.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Security.Cryptography;
using System.Text;

namespace MyClub.PlayUp.DevRunner.Setup;

/// <summary>
/// The gitignored <c>.env</c> file read by Docker Compose.
/// </summary>
internal static class DotEnvFile
{
    /// <summary>
    /// Creates the file with a random password when it does not exist, then reads it. An existing file is never changed.
    /// </summary>
    /// <param name="path">Path of the <c>.env</c> file.</param>
    /// <returns>The variables of the file.</returns>
    public static IReadOnlyDictionary<string, string> ReadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            Create(path);
        }

        return Parse(File.ReadAllLines(path));
    }

    private static void Create(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var writer = new StreamWriter(path, new UTF8Encoding(false), options);
        writer.WriteLine("POSTGRES_DB=myclub_dev");
        writer.WriteLine("POSTGRES_USER=myclub");
        writer.WriteLine($"POSTGRES_PASSWORD={RandomNumberGenerator.GetHexString(32, true)}");
    }

    private static Dictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in lines.Select(static l => l.Trim()))
        {
            var separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0 || line[0] == '#')
            {
                continue;
            }

            values[line[..separator].Trim()] = ParseValue(line[(separator + 1)..].Trim());
        }

        return values;
    }

    private static string ParseValue(string raw)
    {
        if (raw.Length >= 2 && raw[0] is '"' or '\'' && raw[^1] == raw[0])
        {
            return raw[1..^1];
        }

        var comment = raw.IndexOf(" #", StringComparison.Ordinal);
        return comment < 0 ? raw : raw[..comment].TrimEnd();
    }
}
