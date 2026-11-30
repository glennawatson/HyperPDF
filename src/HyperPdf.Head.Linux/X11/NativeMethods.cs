// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HyperPdf.Head.Linux.X11;

/// <summary>Source generated entry points of Xlib (libX11, loaded at run time) for the window head.</summary>
internal static unsafe partial class NativeMethods
{
    /// <summary>The native library name, resolved through <see cref="Core.Platform.NativeLibraries"/>.</summary>
    internal const string Library = "X11";

    /// <summary>The file names libX11 is installed under. Only the development package installs the name without a version.</summary>
    private static readonly string[] FileNames = ["libX11.so.6", "libX11.so"];

    /// <summary>Tells the loader which files hold libX11. Safe to call more than once.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Register() => Core.Platform.NativeLibraries.Register(typeof(NativeMethods).Assembly, Library, FileNames);

    /// <summary>Native <c>XOpenDisplay</c>.</summary>
    /// <param name="name">The UTF-8 display name, or null for the default.</param>
    /// <returns>The display, which is invalid when none can be opened.</returns>
    [LibraryImport(Library, EntryPoint = "XOpenDisplay")]
    internal static partial nint XOpenDisplay(byte* name);

    /// <summary>Native <c>XCloseDisplay</c>, called when the window is let go.</summary>
    /// <param name="display">The raw display.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XCloseDisplay")]
    internal static partial int XCloseDisplay(nint display);

    /// <summary>Native <c>XDefaultScreen</c>.</summary>
    /// <param name="display">The display.</param>
    /// <returns>The screen number.</returns>
    [LibraryImport(Library, EntryPoint = "XDefaultScreen")]
    internal static partial int XDefaultScreen(nint display);

    /// <summary>Native <c>XRootWindow</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="screen">The screen.</param>
    /// <returns>The root window id.</returns>
    [LibraryImport(Library, EntryPoint = "XRootWindow")]
    internal static partial nint XRootWindow(nint display, int screen);

    /// <summary>Native <c>XDefaultVisual</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="screen">The screen.</param>
    /// <returns>The visual.</returns>
    [LibraryImport(Library, EntryPoint = "XDefaultVisual")]
    internal static partial nint XDefaultVisual(nint display, int screen);

    /// <summary>Native <c>XDefaultDepth</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="screen">The screen.</param>
    /// <returns>The depth in bits.</returns>
    [LibraryImport(Library, EntryPoint = "XDefaultDepth")]
    internal static partial int XDefaultDepth(nint display, int screen);

    /// <summary>Native <c>XCreateSimpleWindow</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="parent">The parent window.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="borderWidth">The border width.</param>
    /// <param name="border">The border pixel.</param>
    /// <param name="background">The background pixel.</param>
    /// <returns>The window id.</returns>
    [LibraryImport(Library, EntryPoint = "XCreateSimpleWindow")]
    internal static partial nint XCreateSimpleWindow(nint display, nint parent, int x, int y, uint width, uint height, uint borderWidth, nuint border, nuint background);

    /// <summary>Native <c>XDestroyWindow</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XDestroyWindow")]
    internal static partial int XDestroyWindow(nint display, nint window);

    /// <summary>Native <c>XResizeWindow</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="width">The new width in pixels.</param>
    /// <param name="height">The new height in pixels.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XResizeWindow")]
    internal static partial int XResizeWindow(nint display, nint window, uint width, uint height);

    /// <summary>Native <c>XMapWindow</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XMapWindow")]
    internal static partial int XMapWindow(nint display, nint window);

    /// <summary>Native <c>XSelectInput</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="mask">The event mask.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XSelectInput")]
    internal static partial int XSelectInput(nint display, nint window, nint mask);

    /// <summary>Native <c>XStoreName</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="name">The UTF-8 title with a terminator.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XStoreName")]
    internal static partial int XStoreName(nint display, nint window, byte* name);

    /// <summary>Native <c>XInternAtom</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="name">The UTF-8 atom name with a terminator.</param>
    /// <param name="onlyIfExists">Whether to refuse making a new atom.</param>
    /// <returns>The atom.</returns>
    [LibraryImport(Library, EntryPoint = "XInternAtom")]
    internal static partial nint XInternAtom(nint display, byte* name, int onlyIfExists);

    /// <summary>Native <c>XSetWMProtocols</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="protocols">The atoms.</param>
    /// <param name="count">The atom count.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XSetWMProtocols")]
    internal static partial int XSetWMProtocols(nint display, nint window, nint* protocols, int count);

    /// <summary>Native <c>XPending</c>.</summary>
    /// <param name="display">The display.</param>
    /// <returns>The number of queued events.</returns>
    [LibraryImport(Library, EntryPoint = "XPending")]
    internal static partial int XPending(nint display);

    /// <summary>Native <c>XNextEvent</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="xevent">Receives the event, at least 192 bytes.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XNextEvent")]
    internal static partial int XNextEvent(nint display, byte* xevent);

    /// <summary>Native <c>XCreateGC</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="drawable">The drawable.</param>
    /// <param name="mask">The value mask.</param>
    /// <param name="values">The values, or null.</param>
    /// <returns>The graphics context.</returns>
    [LibraryImport(Library, EntryPoint = "XCreateGC")]
    internal static partial nint XCreateGC(nint display, nint drawable, nuint mask, void* values);

    /// <summary>Native <c>XFreeGC</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="gc">The graphics context.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XFreeGC")]
    internal static partial int XFreeGC(nint display, nint gc);

    /// <summary>Native <c>XCreateImage</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="visual">The visual.</param>
    /// <param name="depth">The depth.</param>
    /// <param name="format">2 for ZPixmap.</param>
    /// <param name="offset">The offset.</param>
    /// <param name="data">The pixel memory, which must come from malloc because XDestroyImage frees it.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="bitmapPad">The scan line padding in bits.</param>
    /// <param name="bytesPerLine">The bytes per line.</param>
    /// <returns>The image.</returns>
    [LibraryImport(Library, EntryPoint = "XCreateImage")]
    internal static partial nint XCreateImage(nint display, nint visual, uint depth, int format, int offset, byte* data, uint width, uint height, int bitmapPad, int bytesPerLine);

    /// <summary>Native <c>XPutImage</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="drawable">The drawable.</param>
    /// <param name="gc">The graphics context.</param>
    /// <param name="image">The image.</param>
    /// <param name="sourceX">The source left edge.</param>
    /// <param name="sourceY">The source top edge.</param>
    /// <param name="destinationX">The destination left edge.</param>
    /// <param name="destinationY">The destination top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XPutImage")]
    internal static partial int XPutImage(nint display, nint drawable, nint gc, nint image, int sourceX, int sourceY, int destinationX, int destinationY, uint width, uint height);

    /// <summary>Native <c>XDestroyImage</c>, which frees the image and its pixel memory.</summary>
    /// <param name="image">The image.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XDestroyImage")]
    internal static partial int XDestroyImage(nint image);

    /// <summary>Native <c>XDefaultScreenOfDisplay</c>.</summary>
    /// <param name="display">The display.</param>
    /// <returns>The Screen structure of the default screen.</returns>
    [LibraryImport(Library, EntryPoint = "XDefaultScreenOfDisplay")]
    internal static partial nint XDefaultScreenOfDisplay(nint display);

    /// <summary>Native <c>XDisplayOfScreen</c>.</summary>
    /// <param name="screen">A Screen structure.</param>
    /// <returns>The display pointer the screen belongs to.</returns>
    [LibraryImport(Library, EntryPoint = "XDisplayOfScreen")]
    internal static partial nint XDisplayOfScreen(nint screen);

    /// <summary>Native <c>XTranslateCoordinates</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="source">The window the point is in.</param>
    /// <param name="destination">The window the point is wanted in, such as the root window for the screen.</param>
    /// <param name="sourceX">The x in the source window.</param>
    /// <param name="sourceY">The y in the source window.</param>
    /// <param name="destinationX">Receives the x in the destination window.</param>
    /// <param name="destinationY">Receives the y in the destination window.</param>
    /// <param name="child">Receives the child window that holds the point, or 0.</param>
    /// <returns>Nonzero when both windows are on the same screen.</returns>
    [LibraryImport(Library, EntryPoint = "XTranslateCoordinates")]
    internal static partial int XTranslateCoordinates(nint display, nint source, nint destination, int sourceX, int sourceY, int* destinationX, int* destinationY, nint* child);

    /// <summary>Native <c>XConnectionNumber</c>.</summary>
    /// <param name="display">The display.</param>
    /// <returns>The file descriptor of the connection to the X server.</returns>
    [LibraryImport(Library, EntryPoint = "XConnectionNumber")]
    internal static partial int XConnectionNumber(nint display);

    /// <summary>Native <c>KeySymToUcs4</c>, which needs no display.</summary>
    /// <param name="symbol">The key symbol.</param>
    /// <returns>The Unicode scalar value the symbol types, or 0 when it types nothing.</returns>
    [LibraryImport(Library, EntryPoint = "KeySymToUcs4")]
    internal static partial uint KeySymToUcs4(nuint symbol);

    /// <summary>Native <c>XStringToKeysym</c>, which needs no display.</summary>
    /// <param name="name">The name of a key symbol as a keyboard map writes it, ending in a zero byte.</param>
    /// <returns>The key symbol, or 0 when the name is not known.</returns>
    [LibraryImport(Library, EntryPoint = "XStringToKeysym")]
    internal static partial nuint XStringToKeysym(byte* name);

    /// <summary>Native <c>XLookupKeysym</c>.</summary>
    /// <param name="keyEvent">The XKeyEvent.</param>
    /// <param name="index">The column of the key map: 0 for the key without Shift.</param>
    /// <returns>The key symbol, or 0 when the key has none.</returns>
    [LibraryImport(Library, EntryPoint = "XLookupKeysym")]
    internal static partial nuint XLookupKeysym(byte* keyEvent, int index);

    /// <summary>Native <c>XGetDefault</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="program">The UTF-8 name of the program or class the setting belongs to, with a terminator.</param>
    /// <param name="option">The UTF-8 name of the setting, with a terminator.</param>
    /// <returns>The setting's text, owned by Xlib, or null when the desktop has not set it.</returns>
    [LibraryImport(Library, EntryPoint = "XGetDefault")]
    internal static partial byte* XGetDefault(nint display, byte* program, byte* option);

    /// <summary>Native <c>XLookupString</c>.</summary>
    /// <param name="keyEvent">The XKeyEvent.</param>
    /// <param name="buffer">Receives the Latin-1 characters of the key.</param>
    /// <param name="capacity">The size of the buffer.</param>
    /// <param name="symbol">Receives the key symbol with Shift and the locks applied.</param>
    /// <param name="status">The compose status, or null.</param>
    /// <returns>The number of characters written.</returns>
    [LibraryImport(Library, EntryPoint = "XLookupString")]
    internal static partial int XLookupString(byte* keyEvent, byte* buffer, int capacity, nuint* symbol, void* status);

    /// <summary>Native <c>XSetSelectionOwner</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="selection">The selection atom.</param>
    /// <param name="owner">The window that owns the selection from now on.</param>
    /// <param name="time">The time of the event that caused it, or 0 for now.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XSetSelectionOwner")]
    internal static partial int XSetSelectionOwner(nint display, nint selection, nint owner, nint time);

    /// <summary>Native <c>XConvertSelection</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="selection">The selection atom.</param>
    /// <param name="target">The type wanted.</param>
    /// <param name="property">The property the owner writes the data into.</param>
    /// <param name="requestor">The window that gets the property.</param>
    /// <param name="time">The time of the event that caused it, or 0 for now.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XConvertSelection")]
    internal static partial int XConvertSelection(nint display, nint selection, nint target, nint property, nint requestor, nint time);

    /// <summary>Native <c>XCheckTypedWindowEvent</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="type">The event type wanted.</param>
    /// <param name="xevent">Receives the event, at least 192 bytes.</param>
    /// <returns>Nonzero when an event of the type was waiting and was taken from the queue.</returns>
    [LibraryImport(Library, EntryPoint = "XCheckTypedWindowEvent")]
    internal static partial int XCheckTypedWindowEvent(nint display, nint window, int type, byte* xevent);

    /// <summary>Native <c>XGetWindowProperty</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="property">The property atom.</param>
    /// <param name="offset">Where to start, in 32-bit units.</param>
    /// <param name="length">How much to read, in 32-bit units.</param>
    /// <param name="delete">Whether the property is removed once read.</param>
    /// <param name="requestType">The type wanted, or 0 for any.</param>
    /// <param name="type">Receives the type.</param>
    /// <param name="format">Receives the bits of one element.</param>
    /// <param name="count">Receives the number of elements.</param>
    /// <param name="remaining">Receives the bytes left unread.</param>
    /// <param name="data">Receives the data, which <see cref="XFree"/> releases.</param>
    /// <returns>0 on success.</returns>
    [LibraryImport(Library, EntryPoint = "XGetWindowProperty")]
    internal static partial int XGetWindowProperty(
        nint display,
        nint window,
        nint property,
        nint offset,
        nint length,
        int delete,
        nint requestType,
        nint* type,
        int* format,
        nuint* count,
        nuint* remaining,
        byte** data);

    /// <summary>Native <c>XFree</c>.</summary>
    /// <param name="data">Memory Xlib allocated.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XFree")]
    internal static partial int XFree(byte* data);

    /// <summary>Native <c>XChangeProperty</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window that gets the property.</param>
    /// <param name="property">The property atom.</param>
    /// <param name="type">The type atom.</param>
    /// <param name="format">The bits of one element: 8, 16 or 32.</param>
    /// <param name="mode">How the data joins what is there: 0 replaces it.</param>
    /// <param name="data">The elements. Elements of format 32 are C longs.</param>
    /// <param name="count">The number of elements.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XChangeProperty")]
    internal static partial int XChangeProperty(nint display, nint window, nint property, nint type, int format, int mode, byte* data, int count);

    /// <summary>Native <c>XSendEvent</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window the event goes to.</param>
    /// <param name="propagate">Whether the event passes to parent windows.</param>
    /// <param name="mask">The event mask, or 0 to send to the client that made the window.</param>
    /// <param name="xevent">The XEvent.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XSendEvent")]
    internal static partial int XSendEvent(nint display, nint window, int propagate, nint mask, byte* xevent);

    /// <summary>Native <c>XCreateFontCursor</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="shape">The shape number in the standard cursor font.</param>
    /// <returns>The cursor.</returns>
    [LibraryImport(Library, EntryPoint = "XCreateFontCursor")]
    internal static partial nint XCreateFontCursor(nint display, uint shape);

    /// <summary>Native <c>XDefineCursor</c>.</summary>
    /// <param name="display">The display.</param>
    /// <param name="window">The window.</param>
    /// <param name="cursor">The cursor, or 0 for the parent's cursor.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XDefineCursor")]
    internal static partial int XDefineCursor(nint display, nint window, nint cursor);

    /// <summary>Native <c>XSetErrorHandler</c>.</summary>
    /// <param name="handler">The function the library calls for an error that no request waits for. Without one the library ends the process.</param>
    /// <returns>The handler that was set before.</returns>
    [LibraryImport(Library, EntryPoint = "XSetErrorHandler")]
    internal static partial nint XSetErrorHandler(delegate* unmanaged[Cdecl]<nint, byte*, int> handler);

    /// <summary>Native <c>XFlush</c>.</summary>
    /// <param name="display">The display.</param>
    /// <returns>The status.</returns>
    [LibraryImport(Library, EntryPoint = "XFlush")]
    internal static partial int XFlush(nint display);
}
