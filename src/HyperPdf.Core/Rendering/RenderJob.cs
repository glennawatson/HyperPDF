// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Rendering;

/// <summary>A request and the scheduler that judges whether its result is still wanted, passed to the surface writer.</summary>
/// <param name="Request">The request.</param>
/// <param name="Scheduler">The scheduler.</param>
internal readonly record struct RenderJob(RenderRequest Request, RenderScheduler Scheduler);
