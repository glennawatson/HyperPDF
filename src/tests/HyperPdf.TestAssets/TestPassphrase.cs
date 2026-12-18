// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;

namespace HyperPdf.TestAssets;

/// <summary>Creates passphrases for disposable PDF and certificate fixtures.</summary>
public static class TestPassphrase
{
    /// <summary>The number of hexadecimal characters in a generated passphrase.</summary>
    private const int Length = 32;

    /// <summary>Creates a passphrase for a generated fixture.</summary>
    /// <returns>A random hexadecimal string.</returns>
    public static string Create() => RandomNumberGenerator.GetHexString(Length);
}
