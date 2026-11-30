// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Editing;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Conformance;

/// <summary>
/// Keeps a document's PDF/A claim true when it is saved. The incremental, compact and linearized writers and the optimiser
/// check the file they are about to write against the level it claims; the writers repair some defects as they write,
/// such as filtered metadata or a broken cross-reference table, so the written bytes are what is checked. When the file
/// breaks a rule, it is first converted at the claimed level with <see cref="PdfAConverter"/>; when that succeeds, the
/// converted file is written instead. The repair applies to the saved file only: the document in memory keeps its state,
/// so the next save repairs it again. Applying the conversion's fixes to the document as an edit is not done, as the
/// conversion rebuilds the file (fonts, metadata, output intent) rather than changing objects in place. When the file
/// cannot be repaired, the claim is removed from the document, as an undoable edit, and the file is written again, so
/// no file is written with a false claim.
/// </summary>
internal static class PdfAClaimGuard
{
    /// <summary>The namespace of the PDF/A identification schema.</summary>
    private const string IdentificationNamespace = "http://www.aiim.org/pdfa/ns/id/";

    /// <summary>The prefix of the PDF/A identification schema.</summary>
    private const string IdentificationPrefix = "pdfaid";

    /// <summary>The undo label of the claim's removal.</summary>
    private const string RemoveLabel = "Remove PDF/A claim";

    /// <summary>Gets the identification properties that make up a claim: part, conformance, revision, amendment and corrigendum.</summary>
    private static XmpChange[] ClaimRemoval =>
    [
        new(new(IdentificationPrefix, IdentificationNamespace, "part", XmpShape.Simple), string.Empty),
        new(new(IdentificationPrefix, IdentificationNamespace, "conformance", XmpShape.Simple), string.Empty),
        new(new(IdentificationPrefix, IdentificationNamespace, "rev", XmpShape.Simple), string.Empty),
        new(new(IdentificationPrefix, IdentificationNamespace, "amd", XmpShape.Simple), string.Empty),
        new(new(IdentificationPrefix, IdentificationNamespace, "corr", XmpShape.Simple), string.Empty),
    ];

    /// <summary>Determines whether the document a writer is saving claims PDF/A, so its output must be checked.</summary>
    /// <param name="store">The objects being written.</param>
    /// <returns><see langword="true"/> when the catalog's XMP names a PDF/A part.</returns>
    internal static bool IsClaimed(PdfObjectStore store) => PdfAClaimReading.ReadPart(store) != 0;

    /// <summary>
    /// Checks a file a writer is about to write against the PDF/A level it claims. A file that breaks a rule is repaired
    /// with font data already on this computer; when it cannot be, the claim is removed from the document being written,
    /// and the writer must write again.
    /// </summary>
    /// <param name="store">The objects being written.</param>
    /// <param name="output">The file the writer produced.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    /// <returns>What to do, or <see langword="null"/> when the file claims no level the standards define.</returns>
    /// <exception cref="PdfException">The claim must be removed, but the document's XMP packet cannot be edited.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfAClaimOutcome? CheckOutput(PdfObjectStore store, byte[] output, CancellationToken cancellationToken) =>
        Conclude(store, output, ValidateOutput(store, output, cancellationToken), cancellationToken);

    /// <summary>
    /// Checks a file against the PDF/A level it claims, using a document the caller has already opened from the same bytes, so
    /// the file is not parsed again. The document also stands for the objects being written when the claim has to be removed.
    /// </summary>
    /// <param name="written">The output, opened.</param>
    /// <param name="output">The bytes <paramref name="written"/> was opened from.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    /// <returns>What to do, or <see langword="null"/> when the file claims no level the standards define.</returns>
    /// <exception cref="PdfException">The claim must be removed, but the document's XMP packet cannot be edited.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfAClaimOutcome? CheckOutput(PdfDocument written, byte[] output, CancellationToken cancellationToken) =>
        Conclude(written.Objects, output, ValidateOpened(written, cancellationToken), cancellationToken);

    /// <summary>
    /// Checks a file a writer is about to write against the PDF/A level it claims. A file that breaks a rule is repaired,
    /// using the fonts embedded in the library; when it cannot be, the claim is removed from the document being written,
    /// and the writer must write again.
    /// </summary>
    /// <param name="store">The objects being written.</param>
    /// <param name="output">The file the writer produced.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    /// <returns>What to do, or <see langword="null"/> when the file claims no level the standards define.</returns>
    /// <exception cref="PdfException">The claim must be removed, but the document's XMP packet cannot be edited.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ValueTask<PdfAClaimOutcome?> CheckOutputAsync(PdfObjectStore store, byte[] output, CancellationToken cancellationToken) =>
        ConcludeAsync(store, output, ValidateOutput(store, output, cancellationToken), cancellationToken);

    /// <summary>
    /// Checks a file against the PDF/A level it claims, using a document the caller has already opened from the same bytes, and
    /// repairing with the fonts embedded in the library.
    /// </summary>
    /// <param name="written">The output, opened.</param>
    /// <param name="output">The bytes <paramref name="written"/> was opened from.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    /// <returns>What to do, or <see langword="null"/> when the file claims no level the standards define.</returns>
    /// <exception cref="PdfException">The claim must be removed, but the document's XMP packet cannot be edited.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ValueTask<PdfAClaimOutcome?> CheckOutputAsync(PdfDocument written, byte[] output, CancellationToken cancellationToken) =>
        ConcludeAsync(written.Objects, output, ValidateOpened(written, cancellationToken), cancellationToken);

    /// <summary>Settles a report: passed, repaired, or the claim removed.</summary>
    /// <param name="store">The objects being written.</param>
    /// <param name="output">The file the writer produced.</param>
    /// <param name="report">The written file's report, or <see langword="null"/> when it claims nothing.</param>
    /// <param name="cancellationToken">Stops the repair.</param>
    /// <returns>What to do.</returns>
    private static PdfAClaimOutcome? Conclude(PdfObjectStore store, byte[] output, PdfAValidationReport? report, CancellationToken cancellationToken)
    {
        if (report is null || report.Passed)
        {
            return report is null ? null : new PdfAClaimOutcome(new(report.Level, false, []), null);
        }

        return Finish(store, report, PdfAClaimRepairs.Repair(output, report.Level, cancellationToken));
    }

    /// <summary>Settles a report, repairing with the fonts embedded in the library.</summary>
    /// <param name="store">The objects being written.</param>
    /// <param name="output">The file the writer produced.</param>
    /// <param name="report">The written file's report, or <see langword="null"/> when it claims nothing.</param>
    /// <param name="cancellationToken">Stops the repair.</param>
    /// <returns>What to do.</returns>
    private static async ValueTask<PdfAClaimOutcome?> ConcludeAsync(PdfObjectStore store, byte[] output, PdfAValidationReport? report, CancellationToken cancellationToken)
    {
        if (report is null || report.Passed)
        {
            return report is null ? null : new PdfAClaimOutcome(new(report.Level, false, []), null);
        }

        return Finish(store, report, await PdfAClaimRepairs.RepairAsync(output, report.Level, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Keeps the repaired file, or removes the claim when there is none.</summary>
    /// <param name="store">The objects being written.</param>
    /// <param name="report">The written file's report.</param>
    /// <param name="repair">The repair attempt.</param>
    /// <returns>What to do.</returns>
    /// <exception cref="PdfException">The claim must be removed, but the document's XMP packet cannot be edited.</exception>
    private static PdfAClaimOutcome Finish(PdfObjectStore store, PdfAValidationReport report, PdfAClaimRepair repair)
    {
        if (repair.File is { } file)
        {
            return new(new(report.Level, false, report.Failed) { Repaired = true, Repairs = repair.Changes }, file);
        }

        // A view over the writer's objects; it is not disposed, as disposing it would close them.
        PdfDocument view = new(store, null);
        PdfDocumentEditing.RunEdit(view, RemoveLabel, PdfChangeKinds.Metadata, PdfCacheScopes.None, view, static (transaction, state) => RemoveClaim(state, transaction));
        return new(new(report.Level, true, report.Failed) { Problems = repair.Problems }, null);
    }

    /// <summary>Validates a written file against the level it claims.</summary>
    /// <param name="store">The objects being written.</param>
    /// <param name="output">The file the writer produced.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    /// <returns>The report, or <see langword="null"/> when the file claims no level the standards define.</returns>
    private static PdfAValidationReport? ValidateOutput(PdfObjectStore store, byte[] output, CancellationToken cancellationToken)
    {
        try
        {
            using var written = PdfDocumentReader.Open(output, null);
            return ValidateOpened(written, cancellationToken);
        }
        catch (PdfException exception) when (exception.Error == PdfError.Password)
        {
            // A file kept encrypted with an open password cannot be read back, and every PDF/A part forbids encryption,
            // so its claim is false (ISO 19005-1 to 4, §6.1.3).
            return PdfALevels.FromClaim(PdfAClaimReading.ReadClaim(store)) is { } level ? EncryptedReport(level) : null;
        }
    }

    /// <summary>Validates an opened file against the level it claims.</summary>
    /// <param name="written">The written file, opened.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    /// <returns>The report, or <see langword="null"/> when the file claims no level the standards define.</returns>
    private static PdfAValidationReport? ValidateOpened(PdfDocument written, CancellationToken cancellationToken) =>
        PdfAValidator.ClaimedLevel(written) is { } claimed ? PdfAValidator.Validate(written, claimed, cancellationToken) : null;

    /// <summary>Builds the report of an encrypted file: it breaks the rule against encryption.</summary>
    /// <param name="level">The level the file claims.</param>
    /// <returns>The report.</returns>
    private static PdfAValidationReport EncryptedReport(PdfALevel level)
    {
        var specification = PdfALevels.Specification(level);
        foreach (var (rule, clause, test) in PdfARuleCatalog.For(level))
        {
            if (rule != PdfARule.Encryption)
            {
                continue;
            }

            PdfARuleResult result = new(specification, clause, test, PdfARuleCatalog.Describe(rule), 1, PdfAContexts.Trailer);
            return new(level, [result], [result], []);
        }

        return new(level, [], [], []);
    }

    /// <summary>Removes the identification properties from the catalog's XMP packet.</summary>
    /// <param name="document">The document.</param>
    /// <param name="transaction">The edit.</param>
    /// <exception cref="PdfException">The packet cannot be edited.</exception>
    private static void RemoveClaim(PdfDocument document, PdfEditTransaction transaction)
    {
        var raw = document.Catalog.GetRaw(KnownName.Metadata);
        if (!raw.IsReference || StoreReading.Resolve(document.Objects, raw).AsStream() is not { } stream
            || !XmpEditor.TryApply(stream.DecodeToArray(), ClaimRemoval, out var packet) || packet is null)
        {
            throw new PdfException(
                "The document claims PDF/A but no longer meets it, and its XMP metadata cannot be edited to remove the claim. "
                + "It was not saved, as the saved file would make a false PDF/A claim.");
        }

        // The packet is written uncompressed, as XMP is meant to be readable by tools that do not parse PDF.
        var dictionary = stream.Dictionary.Clone();
        _ = dictionary.Remove(KnownName.Filter);
        _ = dictionary.Remove(KnownName.DecodeParms);
        _ = dictionary.Remove(KnownName.Length);
        _ = dictionary.Remove(KnownName.DL);
        transaction.Replace(raw.AsReference(), PdfValue.FromStream(new(dictionary, packet)));
    }
}
