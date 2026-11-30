// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Optimizing;
using HyperPdfLibrary;

namespace HyperPdf.ViewModels.Output;

/// <summary>Runs a local batch recipe on a single input at a time.</summary>
internal static class BatchActions
{
    /// <summary>The largest supported action file.</summary>
    private const int MaximumRecipeBytes = 65_536;

    /// <summary>Reads a recipe the user chose.</summary>
    /// <param name="path">The recipe file.</param>
    /// <param name="token">Cancels reading.</param>
    /// <returns>The choices, or null when the file cannot be used.</returns>
    internal static async Task<BatchActionRecipe?> ReadAsync(string path, CancellationToken token)
    {
        try
        {
            await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.Asynchronous);
            if (input.Length > MaximumRecipeBytes)
            {
                return null;
            }

            var recipe = await JsonSerializer.DeserializeAsync(input, BatchActionJsonContext.Default.BatchActionRecipe, token).ConfigureAwait(false);
            return recipe is { Version: BatchActionRecipe.CurrentVersion, HasActions: true } ? recipe : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Applies the actions and saves a new file for one PDF.</summary>
    /// <param name="engine">The local PDF engine.</param>
    /// <param name="input">The source PDF.</param>
    /// <param name="folder">The destination folder.</param>
    /// <param name="recipe">The operations to run.</param>
    /// <param name="token">Stops the current file.</param>
    /// <returns>The file's problem, or null when the processed copy was saved.</returns>
    internal static async Task<string?> ProcessAsync(IDocumentEngine engine, string input, string folder, BatchActionRecipe recipe, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (!engine.CanOpen(input))
            {
                return UiText.Get("Choose PDF files for this action.");
            }

            using var document = await engine.Load(input, null).ToTask(token).ConfigureAwait(false);
            var problem = Clean(document, recipe, token);
            if (problem is not null)
            {
                return problem;
            }

            using var copy = new TemporaryCopy(Path.Combine(folder, $".{Guid.NewGuid():N}.tmp"));
            var saveProblem = await SaveAsync(document, recipe.Optimize, copy.Stream, token).ConfigureAwait(false);
            if (saveProblem is not null)
            {
                return saveProblem;
            }

            copy.MoveToAvailableName(Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(input)}-processed.pdf"), token);
            return null;
        }
        catch (Exception exception) when (exception is DocumentOpenException or PdfException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            token.ThrowIfCancellationRequested();
            ErrorTrace.Write(exception);
            return DescribeFileFailure(exception);
        }
    }

    /// <summary>Gives a short explanation for a file failure the batch can recover from.</summary>
    /// <param name="exception">The failure reported by the engine or filesystem.</param>
    /// <returns>The explanation shown with the file.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string DescribeFileFailure(Exception exception) => exception is DocumentOpenException or PdfException or InvalidDataException
        ? UiText.Get("This PDF could not be read or processed.")
        : UiText.Get("Check that the source is readable and the output folder is writable.");

    /// <summary>Applies the requested cleanup to the isolated input document.</summary>
    /// <param name="document">The document for this file only.</param>
    /// <param name="recipe">The actions requested.</param>
    /// <param name="token">Cancels before cleanup.</param>
    /// <returns>A reason the cleanup could not run, or null.</returns>
    private static string? Clean(IDocument document, BatchActionRecipe recipe, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!recipe.Metadata && !recipe.Scripts && !recipe.Attachments)
        {
            return null;
        }

        if (DocumentFeature<IDocumentSanitizer>.Get(document) is not { } sanitizer)
        {
            return UiText.Get("This PDF does not support the selected cleanup.");
        }

        _ = sanitizer.Sanitize(new(recipe.Metadata, recipe.Scripts, recipe.Attachments, false));
        return null;
    }

    /// <summary>Saves the copy, applying lossless optimisation when selected.</summary>
    /// <param name="document">The processed document.</param>
    /// <param name="optimize">Whether to optimise its output.</param>
    /// <param name="stream">The temporary destination.</param>
    /// <param name="token">Stops the save.</param>
    /// <returns>A reason the copy could not be saved, or null.</returns>
    private static async Task<string?> SaveAsync(IDocument document, bool optimize, Stream stream, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (optimize)
        {
            if (DocumentFeature<IDocumentOptimizer>.Get(document) is not { } optimizer)
            {
                return UiText.Get("This document does not support optimisation.");
            }

            _ = await optimizer.Optimize(stream, new(OptimizePreset.KeepQuality, false, null, false, false), null).ToTask(token).ConfigureAwait(false);
            return null;
        }

        if (DocumentFeature<IDocumentCopyWriter>.Get(document) is not { } writer)
        {
            return UiText.Get("This document engine cannot write a processed copy.");
        }

        return await writer.WriteCopyAsync(stream, token).ConfigureAwait(false) ? null : UiText.Get("The processed PDF could not be written.");
    }
}
