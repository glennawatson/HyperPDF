// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace HyperPdf.TestAssets;

/// <summary>Builds small PDF files from object bodies written as text, for tests that need exact (often damaged) structures.</summary>
public static class MiniPdf
{
    /// <summary>Builds a PDF file whose object <c>n</c> is <c>objects[n - 1]</c>. Object 1 must be the catalog.</summary>
    /// <param name="objects">The object bodies, such as <c>&lt;&lt; /Type /Catalog /Pages 2 0 R &gt;&gt;</c>.</param>
    /// <returns>The file bytes; the cross-reference table is correct.</returns>
    public static byte[] Build(params string[] objects) => BuildWithTrailer(string.Empty, objects);

    /// <summary>Builds a PDF file whose object <c>n</c> is <c>objects[n - 1]</c>, with extra trailer entries. Object 1 must be the catalog.</summary>
    /// <param name="trailerEntries">Trailer entries after <c>/Size</c> and <c>/Root</c>, such as <c>/Encrypt 4 0 R /ID [&lt;00&gt; &lt;00&gt;]</c>.</param>
    /// <param name="objects">The object bodies.</param>
    /// <returns>The file bytes; the cross-reference table is correct.</returns>
    public static byte[] BuildWithTrailer(string trailerEntries, params string[] objects)
    {
        ArgumentNullException.ThrowIfNull(trailerEntries);
        ArgumentNullException.ThrowIfNull(objects);

        // The bytes written so far are counted as each object is added, rather than by encoding the whole output again.
        const string Header = "%PDF-1.7\n";
        var latin1 = Encoding.Latin1;
        var output = new StringBuilder(Header);
        var position = latin1.GetByteCount(Header);
        var offsets = new int[objects.Length];
        for (var i = 0; i < objects.Length; i++)
        {
            offsets[i] = position;
            var written = string.Create(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
            _ = output.Append(written);
            position += latin1.GetByteCount(written);
        }

        var xref = position;
        _ = output.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            _ = output.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        var extra = trailerEntries.Length == 0 ? string.Empty : $" {trailerEntries}";
        _ = output.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R{extra} >>\nstartxref\n{xref}\n%%EOF\n");
        return latin1.GetBytes(output.ToString());
    }

    /// <summary>Creates a one-page PDF with an unsupported security handler and invalid licence data.</summary>
    /// <param name="filter">The exact name of the PDF encryption filter.</param>
    /// <returns>The PDF bytes.</returns>
    public static byte[] BuildWithUnsupportedSecurityHandler(string filter) => BuildWithTrailer(
        "/Encrypt 4 0 R",
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] >>",
        $"<< /Filter /{filter} /EBX_BOOKID (urn:uuid:e44205f8-1556-4877-91f6-41e8ed500a92) /ADEPT_LICENSE (not base64) >>");

    /// <summary>Writes a stream object body with the right /Length.</summary>
    /// <param name="entries">Extra dictionary entries, such as <c>/Subtype /Form</c>.</param>
    /// <param name="data">The stream data; one byte per character.</param>
    /// <returns>The object body.</returns>
    public static string Stream(string entries, string data)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(data);
        return string.Create(CultureInfo.InvariantCulture, $"<< {entries} /Length {data.Length} >>\nstream\n{data}\nendstream");
    }
}
