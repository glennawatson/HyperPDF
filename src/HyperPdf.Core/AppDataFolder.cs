// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core;

/// <summary>
/// Finds the folder holding the files that ship with the app, such as the licence notices and the text recognition data. Beside
/// the program on Linux and Windows, and in the <c>Resources</c> folder of the bundle on macOS, where a data file in the folder
/// of the program would fail the bundle's code signature check.
/// </summary>
public static class AppDataFolder
{
    /// <summary>The name of the folder holding a macOS bundle's program.</summary>
    private const string ProgramFolder = "MacOS";

    /// <summary>The name of the folder holding a macOS bundle's contents.</summary>
    private const string BundleContents = "Contents";

    /// <summary>The name of the folder holding a macOS bundle's data files.</summary>
    private const string ResourcesFolder = "Resources";

    /// <summary>Gets the folder holding the files that ship with the running app.</summary>
    public static string Folder => Resolve(AppContext.BaseDirectory);

    /// <summary>Works out the folder holding the files that ship with an app.</summary>
    /// <param name="programDirectory">The folder holding the program.</param>
    /// <returns>The sibling <c>Resources</c> folder when the program is in a macOS bundle's <c>Contents/MacOS</c>, otherwise the program's own folder.</returns>
    public static string Resolve(string programDirectory)
    {
        ArgumentNullException.ThrowIfNull(programDirectory);
        var program = Path.TrimEndingDirectorySeparator(programDirectory);
        return Path.GetFileName(program) == ProgramFolder && Path.GetDirectoryName(program) is { Length: > 0 } contents && Path.GetFileName(contents) == BundleContents
            ? Path.Combine(contents, ResourcesFolder)
            : programDirectory;
    }
}
