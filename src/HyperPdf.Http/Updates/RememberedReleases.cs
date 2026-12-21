// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Updates;

namespace HyperPdf.Http.Updates;

/// <summary>What the kept release list last offered, and for which file and copy, so a file that has not changed is not read or chosen from again.</summary>
/// <param name="WrittenAt">When the file was written, in UTC.</param>
/// <param name="Current">The running version the offer was chosen for.</param>
/// <param name="Target">The copy the offer was chosen for.</param>
/// <param name="Offered">A signal giving the newer release, or <see langword="null"/> when the list held none, made once and given to each hour after.</param>
[DebuggerDisplay("RememberedReleases: {WrittenAt}")]
internal sealed record RememberedReleases(DateTime WrittenAt, ReleaseVersion Current, UpdateTarget Target, IObservable<UpdateOffer?> Offered);
