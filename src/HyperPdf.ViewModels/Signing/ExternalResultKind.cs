// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Signing;

/// <summary>What an external signer gives back.</summary>
public enum ExternalResultKind
{
    /// <summary>Only the signature value over the bytes to sign; the app builds the signature container.</summary>
    SignatureValue = 0,

    /// <summary>A whole signature container (CMS) that a signing service built over the document digest.</summary>
    Container = 1,
}
