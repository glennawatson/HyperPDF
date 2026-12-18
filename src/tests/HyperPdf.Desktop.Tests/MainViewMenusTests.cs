// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.Desktop.Views;
using HyperPdf.Engine;
using HyperPdf.Localisation;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Binds the main window's layout and checks its menus show the string table's text and open from the keyboard.</summary>
public sealed class MainViewMenusTests
{
    /// <summary>Verifies that the menu titles show the translated text and that Alt with File's access key opens it with its first item lit.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that completes when the test ends.</returns>
    [Test]
    public async Task Menus_ShowTheirTextAndOpenByAccessKey(CancellationToken cancellationToken)
    {
        var folder = Directory.CreateTempSubdirectory("hyperpdf-main-menus").FullName;
        try
        {
            using var backend = new CpuRenderBackend(static (_, _, _) => { });
            backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
            using var services = new AppServices(new SettingsStore(Path.Combine(folder, "settings.json")), new HyperPdfEngine(), new FallbackPlatform(), new CpuRenderHead(backend));
            using var main = new MainViewModel(services);
            var window = new MainView();
            using var bindings = window.Bind(main, NullLogger.Instance);
            var open = false;
            IElement? lit = null;

            await ViewPictures.DrawAsync(
                backend,
                window.Content,
                "main-file-menu.png",
                host =>
                {
                    _ = ElementInput.Handle(host, new(WindowEventKind.KeyDown, 0, 0, (uint)Key.F, (uint)KeyModifiers.Alt));
                    open = host.IsMenuOpen;
                    lit = host.MenuFocus;
                },
                cancellationToken);

            await Assert.That(window.FileMenu.Text).IsEqualTo(ResourceCatalog.UiText.Get("_File"));
            await Assert.That(open).IsTrue();
            await Assert.That(lit?.Parent).IsSameReferenceAs(window.FileMenu);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
