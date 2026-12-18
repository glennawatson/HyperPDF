// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Signatures;

/// <summary>The PAdES baseline signature level (ETSI EN 319 142-1) reached by a signature's stored structure and evidence.</summary>
public enum SignaturePadesLevel
{
    /// <summary>No PAdES baseline level.</summary>
    None = 0,

    /// <summary>Baseline B: a CAdES signature with the required signed attributes.</summary>
    BaselineB = 1,

    /// <summary>Baseline T: Baseline B plus a valid signature or document timestamp.</summary>
    BaselineT = 2,

    /// <summary>Baseline LT: Baseline T plus stored certificates and revocation data.</summary>
    BaselineLt = 3,

    /// <summary>Baseline LTA: Baseline LT plus a later document timestamp covering the whole file.</summary>
    BaselineLta = 4,
}
