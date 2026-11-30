// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Cms;

/// <summary>A CMS signer's signature algorithm.</summary>
/// <param name="Kind">The kind of algorithm.</param>
/// <param name="Digest">The digest the identifier names for ECDSA, or <see cref="CmsDigestAlgorithm.Unknown"/> when it names none.</param>
[DebuggerDisplay("CmsSignatureAlgorithm: {Kind} {Digest}")]
internal readonly record struct CmsSignatureAlgorithm(CmsSignatureKind Kind, CmsDigestAlgorithm Digest);
