// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Tests.Vision;

/// <summary>The numbers ONNX gives the parts of a graph.</summary>
internal enum GraphField
{
    /// <summary>An operation.</summary>
    Node = 1,

    /// <summary>The graph's name.</summary>
    Name = 2,

    /// <summary>A constant.</summary>
    Initializer = 5,

    /// <summary>Something the graph reads.</summary>
    Input = 11,

    /// <summary>Something the graph makes.</summary>
    Output = 12,
}
