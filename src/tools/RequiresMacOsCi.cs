#!/usr/bin/env -S dotnet run --file
#:property TargetFramework=net11.0
#:property TargetFrameworks=net11.0
#:include ScriptProcess.cs

// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Scripts;

const int diffTimeoutSeconds = 30;

var eventName = Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME");

var baseCommit = eventName switch
{
    // Checkout builds the test merge commit, whose first parent is the base it tests against.
    "pull_request" => "HEAD^1",
    "push" => Environment.GetEnvironmentVariable("CI_BEFORE_SHA"),
    _ => null,
};

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(diffTimeoutSeconds));

var required = await RequiresMacOsAsync(baseCommit, timeout.Token);

var result = $"required={(required ? "true" : "false")}";

Console.WriteLine(result);

if (Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } output)
{
    await File.AppendAllLinesAsync(output, [result], timeout.Token);
}

static async Task<bool> RequiresMacOsAsync(string? baseCommit, CancellationToken cancellationToken)
{
    if (string.IsNullOrEmpty(baseCommit))
    {
        return true;
    }

    // Git's default wildcards span directory separators, so these cover both files and project directories.
    string[] pathspecs =
    [
        ":(icase)src/*macos*",
        ":(icase)src/*cocoa*",
        ":(icase)src/*metal*",
        ":(icase)packaging/*macos*",
        ":(glob)src/HyperPdf.Viewer*/*.csproj",
        ":(glob)src/**/Services/*Platform*.cs",
        ":(glob)src/**/Services/*SpellCheck*.cs",
        ":(glob)src/tools/Script*.cs",
        ":(glob)**/Directory.*",
        ":(glob)**/*.sln*",
        ":(glob)**/global.json",
        ":(glob)**/testconfig.json",
        ":(glob)**/.editorconfig",
        ":(glob).github/workflows/*ci*.y*ml",
        ":(glob).github/workflows/*release*.y*ml",
    ];

    // Disable rename detection so a file moved out of a macOS project still counts as a change.
    var status = await ScriptProcess.RunAsync(
        "git",
        ["diff", "--quiet", "--no-ext-diff", "--no-renames", "--end-of-options", baseCommit, "HEAD", "--", .. pathspecs],
        ScriptProcess.Root(),
        cancellationToken);

    // A failed diff gives us no evidence that it is safe to skip the jobs.
    return status != 0;
}
