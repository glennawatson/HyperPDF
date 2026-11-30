// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace HyperPdf.Rendering.Direct3D12.Interop;

/// <summary>The native D3D12_INPUT_ELEMENT_DESC structure, in the field order and layout of the C structure.</summary>
/// <param name="SemanticName">The null terminated ASCII semantic name.</param>
/// <param name="SemanticIndex">The semantic index.</param>
/// <param name="Format">The element format.</param>
/// <param name="InputSlot">The vertex buffer slot.</param>
/// <param name="AlignedByteOffset">The offset of the element in a vertex.</param>
/// <param name="InputSlotClass">0 for per vertex data.</param>
/// <param name="InstanceDataStepRate">The instances drawn per element.</param>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct InputElementDescription(
    ulong SemanticName,
    uint SemanticIndex,
    uint Format,
    uint InputSlot,
    uint AlignedByteOffset,
    uint InputSlotClass,
    uint InstanceDataStepRate);
