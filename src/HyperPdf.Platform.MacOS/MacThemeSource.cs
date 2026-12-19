// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Platform.MacOS;

/// <summary>
/// Follows macOS's light or dark appearance, accent colour and Reduce Motion setting, and publishes them again when the
/// appearance or accent changes (macOS announces both as distributed notifications).
/// </summary>
[DebuggerDisplay("MacThemeSource: macOS colours")]
public sealed unsafe class MacThemeSource : IDesktopThemeSource
{
    /// <summary>Initializes a new instance of the <see cref="MacThemeSource"/> class.</summary>
    public MacThemeSource() =>
        Palette = new(Signal.Defer(static () => Signal.Using(static () => new ChangeObserver(), static observer => observer.Changes)
            .Select(static _ => MacThemeColors.Read())
            .StartWith(MacThemeColors.Read())
            .DistinctUntilChanged()));

    /// <inheritdoc/>
    public AsObservableSignal<DesktopPalette?> Palette { get; }

    /// <summary>Listens for appearance changes on the distributed notification centre while alive.</summary>
    [DebuggerDisplay("ChangeObserver: Appearance changes")]
    private sealed class ChangeObserver : IDisposable
    {
        /// <summary>Deliver notifications straight away (CFNotificationSuspensionBehaviorDeliverImmediately).</summary>
        private const nint DeliverImmediately = 4;

        /// <summary>The notifications announcing an appearance or accent change.</summary>
        private static readonly string[] ChangeNotifications = ["AppleInterfaceThemeChangedNotification", "AppleColorPreferencesChangedNotification"];

        /// <summary>The changes.</summary>
        private readonly Signal<RxVoid> _changes = new();

        /// <summary>Identifies this observer to Core Foundation.</summary>
        private GCHandle _self;

        /// <summary>Initializes a new instance of the <see cref="ChangeObserver"/> class and starts listening.</summary>
        internal ChangeObserver()
        {
            _self = GCHandle.Alloc(this);
            var center = NativeMethods.GetDistributedCenter();
            foreach (var name in ChangeNotifications)
            {
                var notification = Foundation.CreateString(name);
                NativeMethods.AddObserver(center, GCHandle.ToIntPtr(_self), &OnChanged, notification, 0, DeliverImmediately);
                NativeMethods.Release(notification);
            }

            Changes = new(_changes);
        }

        /// <summary>Gets the changes.</summary>
        internal AsObservableSignal<RxVoid> Changes { get; }

        /// <inheritdoc/>
        public void Dispose()
        {
            NativeMethods.RemoveEveryObserver(NativeMethods.GetDistributedCenter(), GCHandle.ToIntPtr(_self));
            _self.Free();
            _changes.Dispose();
        }

        /// <summary>Called by Core Foundation when the appearance changes.</summary>
        /// <param name="center">The centre.</param>
        /// <param name="observer">This observer's handle.</param>
        /// <param name="name">The notification name.</param>
        /// <param name="sender">The sender.</param>
        /// <param name="userInfo">The details.</param>
        [UnmanagedCallersOnly]
        private static void OnChanged(nint center, nint observer, nint name, nint sender, nint userInfo)
        {
            if (GCHandle.FromIntPtr(observer).Target is ChangeObserver self)
            {
                self._changes.OnNext(RxVoid.Default);
            }
        }
    }
}
