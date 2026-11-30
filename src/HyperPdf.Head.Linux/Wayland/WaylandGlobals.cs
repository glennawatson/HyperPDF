// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Head.Linux.Wayland;

/// <summary>The globals the head needs, as the compositor advertised them.</summary>
internal sealed class WaylandGlobals
{
    /// <summary>Gets the compositor global.</summary>
    internal WaylandGlobal Compositor { get; private set; }

    /// <summary>Gets the shared memory global.</summary>
    internal WaylandGlobal Shm { get; private set; }

    /// <summary>Gets the xdg shell global.</summary>
    internal WaylandGlobal WmBase { get; private set; }

    /// <summary>Gets the exporter that gives desktop dialogs a parent window.</summary>
    internal WaylandGlobal Exporter { get; private set; }

    /// <summary>Gets the seat global, which stays empty on a machine with no input device.</summary>
    internal WaylandGlobal Seat { get; private set; }

    /// <summary>Gets the clipboard manager global, which stays empty on a compositor that has none.</summary>
    internal WaylandGlobal DataDeviceManager { get; private set; }

    /// <summary>Gets the first display global that reports a scale, which stays empty on a compositor too old to report one.</summary>
    internal WaylandGlobal Output { get; private set; }

    /// <summary>Gets the global that reports scales that are not whole numbers, empty when the compositor has none.</summary>
    internal WaylandGlobal FractionalScale { get; private set; }

    /// <summary>Gets the global that takes GPU images as buffers, empty when the compositor has none.</summary>
    internal WaylandGlobal Dmabuf { get; private set; }

    /// <summary>Gets the global that shows a surface at another size than its buffer, empty when the compositor has none.</summary>
    internal WaylandGlobal Viewporter { get; private set; }

    /// <summary>Gets the global that lets the compositor draw the window's title bar and frame, empty when the compositor has none.</summary>
    internal WaylandGlobal Decoration { get; private set; }

    /// <summary>Keeps a global when it is one the head uses.</summary>
    /// <param name="interfaceName">The interface name.</param>
    /// <param name="global">The advertised global.</param>
    internal void Record(string? interfaceName, in WaylandGlobal global)
    {
        switch (interfaceName)
        {
            case WaylandProtocol.CompositorInterface:
                {
                    Compositor = global;
                    break;
                }

            case WaylandProtocol.ShmInterface:
                {
                    Shm = global;
                    break;
                }

            case WaylandProtocol.WmBaseInterface:
                {
                    WmBase = global;
                    break;
                }

            case WaylandProtocol.SeatInterface when Seat.Name == 0:
                {
                    Seat = global;
                    break;
                }

            case WaylandProtocol.ExporterInterface:
                {
                    Exporter = global;
                    break;
                }

            case WaylandProtocol.DataDeviceManagerInterface:
                {
                    DataDeviceManager = global;
                    break;
                }

            default:
                {
                    RecordRendering(interfaceName, global);
                    break;
                }
        }
    }

    /// <summary>Keeps the globals that control buffers, scaling and window decoration.</summary>
    /// <param name="interfaceName">The interface name.</param>
    /// <param name="global">The advertised global.</param>
    private void RecordRendering(string? interfaceName, in WaylandGlobal global)
    {
        switch (interfaceName)
        {
            case WaylandProtocol.FractionalScaleManagerInterface:
                {
                    FractionalScale = global;
                    break;
                }

            case WaylandDmabufPool.Interface:
                {
                    Dmabuf = global;
                    break;
                }

            case WaylandProtocol.ViewporterInterface:
                {
                    Viewporter = global;
                    break;
                }

            case WaylandProtocol.DecorationManagerInterface:
                {
                    Decoration = global;
                    break;
                }

            case WaylandProtocol.OutputInterface when Output.Name == 0 && global.Version >= WaylandProtocol.OutputVersion:
                {
                    Output = global;
                    break;
                }
        }
    }
}
