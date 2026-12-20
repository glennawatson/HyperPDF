// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Works out the change that carries an object's box onto another, and the box a change carries one to.</summary>
public static class PageObjectBoxes
{
    /// <summary>Gets the change that carries one box onto another: the scale about the old corner, then the move.</summary>
    /// <param name="from">The old box.</param>
    /// <param name="to">The new box.</param>
    /// <returns>The change in page space.</returns>
    public static System.Numerics.Matrix3x2 Fit(PageRect from, PageRect to)
    {
        var scaleX = from.Width > 0 ? to.Width / from.Width : 1F;
        var scaleY = from.Height > 0 ? to.Height / from.Height : 1F;
        return System.Numerics.Matrix3x2.CreateTranslation(-from.Left, -from.Top)
            * System.Numerics.Matrix3x2.CreateScale(scaleX, scaleY)
            * System.Numerics.Matrix3x2.CreateTranslation(to.Left, to.Top);
    }

    /// <summary>Gets the box a change carries a box to: the box around the four moved corners.</summary>
    /// <param name="box">The box.</param>
    /// <param name="change">The change in page space.</param>
    /// <returns>The box around the result.</returns>
    public static PageRect Carry(PageRect box, System.Numerics.Matrix3x2 change)
    {
        var a = System.Numerics.Vector2.Transform(new(box.Left, box.Top), change);
        var b = System.Numerics.Vector2.Transform(new(box.Right, box.Top), change);
        var c = System.Numerics.Vector2.Transform(new(box.Right, box.Bottom), change);
        var d = System.Numerics.Vector2.Transform(new(box.Left, box.Bottom), change);
        return PageRect.FromEdges(
            MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)),
            MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)),
            MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)),
            MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)));
    }
}
