// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using HyperPdfLibrary;
using HyperPdfLibrary.Interchange;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Writes one spreadsheet row for each local form response, with a column for every field name.</summary>
internal static class FormResponsesCsv
{
    /// <summary>Combines the selected local FDF and XFDF files.</summary>
    /// <param name="destination">The temporary CSV stream.</param>
    /// <param name="paths">The response files in the order chosen.</param>
    /// <param name="cancellationToken">Cancels reading and writing.</param>
    /// <returns>Whether all the responses were saved.</returns>
    internal static async Task<bool> WriteAsync(Stream destination, string[] paths, CancellationToken cancellationToken)
    {
        var rows = new Response[paths.Length];
        var columns = new SortedSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < paths.Length; i++)
        {
            rows[i] = await ReadAsync(paths[i], columns, cancellationToken).ConfigureAwait(false);
        }

        await using var writer = new StreamWriter(destination, Encoding.UTF8, leaveOpen: true);
        var row = new StringBuilder(LocalReviewReports.Cell(UiText.Get("Source file")));
        foreach (var column in columns)
        {
            AppendCell(row, column);
        }

        await writer.WriteLineAsync(row, cancellationToken).ConfigureAwait(false);
        foreach (var response in rows)
        {
            _ = row.Clear().Append(LocalReviewReports.Cell(response.Name));
            foreach (var column in columns)
            {
                AppendCell(row, response.Fields.GetValueOrDefault(column) ?? string.Empty);
            }

            await writer.WriteLineAsync(row, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Reads a response and adds its fields to the spreadsheet's columns.</summary>
    /// <param name="path">The chosen response file.</param>
    /// <param name="columns">Receives the field names.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The response row.</returns>
    /// <exception cref="IOException">A response file cannot be read.</exception>
    private static async Task<Response> ReadAsync(string path, SortedSet<string> columns, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(path);
        var data = await FormDataFiles.ReadAsync(path, cancellationToken).ConfigureAwait(false)
                   ?? throw new IOException(UiText.Format("Could not read {0}. Choose an FDF or XFDF file under 16 MiB.", name));
        var fields = ReadFields(data, name);
        cancellationToken.ThrowIfCancellationRequested();
        var values = new Dictionary<string, string>(fields.Count, StringComparer.Ordinal);
        foreach (var field in fields)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = columns.Add(field.Name);
            values[field.Name] = string.Join('\n', field.Values);
        }

        return new(name, values);
    }

    /// <summary>Reads form fields without applying the response to a PDF.</summary>
    /// <param name="data">The response bytes.</param>
    /// <param name="name">The displayed file name.</param>
    /// <returns>The response fields.</returns>
    /// <exception cref="IOException">The response is invalid or has no form answers.</exception>
    private static List<PdfInterchangeField> ReadFields(byte[] data, string name)
    {
        try
        {
            var response = data.AsSpan().StartsWith("%FDF"u8) ? FdfReader.Read(data) : XfdfReader.Read(data);
            return response.Fields.Count > 0
                ? response.Fields
                : throw new IOException(UiText.Format("No form answers were found in {0}.", name));
        }
        catch (PdfException exception)
        {
            throw new IOException(UiText.Format("{0} is not a valid FDF or XFDF response.", name), exception);
        }
    }

    /// <summary>Appends a quoted spreadsheet cell.</summary>
    /// <param name="row">The current CSV row.</param>
    /// <param name="text">The field name or value.</param>
    private static void AppendCell(StringBuilder row, string text) => _ = row.Append(',').Append(LocalReviewReports.Cell(text));

    /// <summary>One response file and its field values.</summary>
    /// <param name="Name">The file name.</param>
    /// <param name="Fields">The values by fully qualified field name.</param>
    [DebuggerDisplay("Response: {Name}, {Fields.Count} fields")]
    private sealed record Response(string Name, Dictionary<string, string> Fields);
}
