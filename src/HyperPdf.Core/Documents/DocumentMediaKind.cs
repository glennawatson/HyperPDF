// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>The kinds of annotation that carry sound, video or 3D models.</summary>
public enum DocumentMediaKind
{
    /// <summary>A sound annotation.</summary>
    Sound = 0,

    /// <summary>A screen annotation, whose rendition holds a media clip.</summary>
    Screen = 1,

    /// <summary>A rich media annotation, whose assets hold audio or video.</summary>
    RichMedia = 2,

    /// <summary>A 3D annotation holding an embedded U3D or PRC model.</summary>
    ThreeD = 3,
}
