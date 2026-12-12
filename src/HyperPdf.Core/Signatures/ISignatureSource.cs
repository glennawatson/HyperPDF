// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.Core.Signatures;

/// <summary>Reads a document's digital signatures. Safe to call from any thread.</summary>
public interface ISignatureSource : IDocumentFeature
{
    /// <summary>Gets the number of digital signatures.</summary>
    int SignatureCount { get; }

    /// <summary>Reads every digital signature.</summary>
    /// <returns>The signatures as stored.</returns>
    RawSignature[] GetSignatures();

    /// <summary>Checks signatures against the document's signed revisions.</summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The checked signatures.</returns>
    DocumentSignature[] ValidateSignatures(CancellationToken cancellationToken);
}
