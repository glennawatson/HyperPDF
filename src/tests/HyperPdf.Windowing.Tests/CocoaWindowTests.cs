// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Reflection;
using HyperPdf.TestAssets;

namespace HyperPdf.Windowing.Tests;

/// <summary>
/// Runs the viewer in a real Cocoa window. AppKit only works on a process's main thread, which a test does not have, so the test
/// starts the window run program and reads what it reports. The test skips on other operating systems.
/// </summary>
public sealed class CocoaWindowTests
{
    /// <summary>The pages in the test document.</summary>
    private const int Pages = 3;

    /// <summary>The lines of text on each page.</summary>
    private const int Lines = 20;

    /// <summary>The longest the window run may take, in seconds.</summary>
    private const double TimeoutSeconds = 180;

    /// <summary>The viewer opens a Cocoa window, draws a document and publishes it to VoiceOver.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ViewerRunsInACocoaWindow(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsMacOS())
        {
            Skip.Test("Cocoa windows only run on macOS.");
            return;
        }

        var program = typeof(CocoaWindowTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(static metadata => metadata.Key == "CocoaWindowRunner")?.Value;
        if (program is null)
        {
            Skip.Test("The macOS workload build is disabled.");
            return;
        }

        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true"
            && Environment.GetEnvironmentVariable("HYPERPDF_RUN_COCOA_TEST") != "1")
        {
            Skip.Test("Build the solution on macOS and set HYPERPDF_RUN_COCOA_TEST=1 to open a real Cocoa window.");
            return;
        }

        var folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-cocoa-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(folder);
        try
        {
            var document = Path.Combine(folder, "cocoa.pdf");
            await File.WriteAllBytesAsync(document, TestPdf.CreateTextFilled(Pages, Lines), cancellationToken);
            var report = await RunAsync(program, document, folder, cancellationToken);

            await Assert.That(report).Contains("viewer: drawn");
            await Assert.That(report).Contains("accessibility: document published");
            await Assert.That(report).Contains("result: ok");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Starts the window run program and waits for it to end.</summary>
    /// <param name="program">The executable inside the Cocoa test app bundle.</param>
    /// <param name="document">The document it opens.</param>
    /// <param name="folder">A folder for its settings.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>What the program wrote, ending with its verdict when it ran to the end.</returns>
    /// <exception cref="InvalidOperationException">The program could not be started.</exception>
    private static async Task<string> RunAsync(string program, string document, string folder, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(document);
        start.ArgumentList.Add(folder);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("The window run program did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            // A window run that hangs is ended, which closes its output, so the test can report what it wrote up to then.
            process.Kill(true);
        }

        return $"{await output}{await errors}";
    }
}
