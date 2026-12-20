// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Snaps a place to the guides and the grid.</summary>
internal static class GuideSnapping
{
    /// <summary>Aligns the closest of the two edges on one axis.</summary>
    /// <param name="lines">The guides on the current page.</param>
    /// <param name="vertical">The guide orientation.</param>
    /// <param name="leading">The position of the left or top edge.</param>
    /// <param name="trailing">The position of the right or bottom edge.</param>
    /// <param name="tolerance">The maximum distance to a guide in points.</param>
    /// <param name="fallback">The leading edge's position when no guide is close.</param>
    /// <returns>The leading edge after snapping either edge.</returns>
    internal static float SnapAxis(IReadOnlyList<PageGuide> lines, bool vertical, float leading, float trailing, float tolerance, float fallback)
    {
        var closest = tolerance;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Vertical != vertical)
            {
                continue;
            }

            var leadShift = line.Points - leading;
            var trailShift = line.Points - trailing;
            var leadDistance = MathF.Abs(leadShift);
            var trailDistance = MathF.Abs(trailShift);
            var distance = MathF.Min(leadDistance, trailDistance);
            if (distance > closest)
            {
                continue;
            }

            closest = distance;
            fallback = leading + (leadDistance <= trailDistance ? leadShift : trailShift);
        }

        return fallback;
    }
}
