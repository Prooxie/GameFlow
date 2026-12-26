using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GameFlow.App.Bootstrap;
using GameFlow.App.Converters;
using GameFlow.App.Services;
using GameFlow.App.ViewModels;
using GameFlow.App.Views;
using GameFlow.Core.Enums;
using GameFlow.Core.Models;
using GameFlow.Infrastructure.Configuration;
using GameFlow.Infrastructure.Localization;
using GameFlow.Infrastructure.Profiles;
using GameFlow.Infrastructure.Runtime;
using GameFlow.Infrastructure.Runtime.Input;
using GameFlow.Infrastructure.Runtime.Slots;
using GameFlow.Infrastructure.Runtime.Web.Overlay;
using GameFlow.Infrastructure.Theming;
using GameFlow.Infrastructure.Theming.Flee;
using GameFlow.Infrastructure.Theming.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace GameFlow.Ui.Tests;

public sealed class DeviceFlowTests(UiFixture fixture) : IClassFixture<UiFixture>
{
    [Fact]
    public Task FailedSlotSaveCanBeRetriedFromTheHeader() => Run(services =>
    {
        var registry = services.GetRequiredService<SlotRegistry>();
        var window = services.GetRequiredService<ShellWindow>();
        window.DataContext = services.GetRequiredService<ShellViewModel>();
        window.Show();
        try
        {
            var retry = window.FindControl<Button>("RetrySlotSave")!;
            Assert.False(retry.IsEffectivelyVisible);
            var path = AppPaths.SlotsFile;
            Directory.CreateDirectory(path);
            try
            {
                registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360);
                Dispatcher.UIThread.RunJobs();
                Assert.True(retry.IsEffectivelyVisible);
            }
            finally { Directory.Delete(path); }
            window.UpdateLayout();
            var position = retry.TranslatePoint(new Point(retry.Bounds.Width / 2, retry.Bounds.Height / 2), window)!.Value;
            window.MouseDown(position, MouseButton.Left);
            window.MouseUp(position, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.True(File.Exists(path));
            Assert.False(retry.IsEffectivelyVisible);
        }
        finally { window.Close(); }
        return Task.CompletedTask;
    });

    [Fact]
    public Task FailedJoinCanRetryWithoutReenteringTheAddress() => Run(async services =>
    {
        using var host = PadLink.Host(0, loopbackOnly: true);
        var registry = services.GetRequiredService<SlotRegistry>();
        var slot = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        var panel = services.GetRequiredService<ShellViewModel>().SlotsPanel;
        panel.SelectedSlot = panel.Slots.Single(row => row.Id == slot.Id);
        panel.Address = "127.0.0.1";
        panel.Port = "65536";
        panel.JoinCommand.Execute(null);
        Assert.Equal(UiTextResources.Get("UiPortMustBeBetween1024And65535"), panel.LinkStatus);
        panel.Port = host.Port.ToString();
        panel.Invite = Convert.ToBase64String(new byte[56]);
        panel.JoinCommand.Execute(null);
        Assert.True(panel.Linked);
        Assert.False(panel.HasHostAddresses);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (panel.Linked) await Task.Delay(50, deadline.Token);
        Assert.Equal("127.0.0.1", panel.Address);
        Assert.Empty(registry.Links);
        panel.Invite = host.Invite;
        panel.JoinCommand.Execute(null);
        while (host.GuestCount == 0) await Task.Delay(50, deadline.Token);
        panel.SlotEnabled = false;
        Assert.False(panel.Linked);
        Assert.Empty(registry.Links);
    });

    [Fact]
    public Task CopyHostAddressUsesTheChosenInterfaceWithoutTheInvitation() => Run(async services =>
    {
        var registry = services.GetRequiredService<SlotRegistry>();
        var slot = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        var model = services.GetRequiredService<ShellViewModel>();
        var window = services.GetRequiredService<ShellWindow>();
        window.DataContext = model;
        window.Show();
        try
        {
            model.OpenSharedPlayCommand.Execute(slot.Id);
            Dispatcher.UIThread.RunJobs();
            model.SlotsPanel.Invite = "private";
            var list = window.FindControl<ItemsControl>("SharedHostAddresses")!;
            list.ItemsSource = new[] { "192.168.1.3", "10.8.0.2" };
            list.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            var fields = list.GetVisualDescendants().OfType<TextBox>().ToList();
            Assert.All(fields, field => Assert.True(field.IsReadOnly));
            Assert.Equal(["192.168.1.3", "10.8.0.2"], fields.Select(field => field.Text));
            var copy = list.GetVisualDescendants().OfType<Button>().Single(b => b.DataContext as string == "10.8.0.2");
            copy.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("10.8.0.2", await window.Clipboard!.TryGetTextAsync());
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task HostingShowsAddressPortAndInvitationOnlyForTheHostedSlot() => Run(services =>
    {
        var registry = services.GetRequiredService<SlotRegistry>();
        var first = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        var second = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        var model = services.GetRequiredService<ShellViewModel>();
        var panel = model.SlotsPanel;
        using var host = PadLink.Host(0, loopbackOnly: true);
        Assert.True(registry.Links.TryAdd(first.Id, host));
        panel.SelectedSlot = panel.Slots.Single(row => row.Id == second.Id);
        Assert.False(panel.HasHostAddresses);
        panel.SelectedSlot = panel.Slots.Single(row => row.Id == first.Id);
        Assert.True(panel.HasHostAddresses);
        Assert.Equal(["127.0.0.1"], panel.HostAddresses);
        Assert.Equal(host.Port.ToString(), panel.Port);
        Assert.Equal(host.Invite, panel.Invite);
        panel.StopLinkCommand.Execute(null);
        Assert.False(panel.HasHostAddresses);
        Assert.Empty(panel.Invite);
        return Task.CompletedTask;
    });

    [Fact]
    public Task EmptyDashboardAndActivityKeepCompactAlignedRows() => Run(async services =>
    {
        HostBuilderFactory.InstallBundledThemes();
        var folder = Environment.GetEnvironmentVariable("GAMEFLOW_LAYOUT_SCREENSHOTS");
        var registry = services.GetRequiredService<SlotRegistry>();
        var model = services.GetRequiredService<ShellViewModel>();
        var window = services.GetRequiredService<ShellWindow>();
        window.DataContext = model;
        window.Width = 940;
        window.Height = 650;
        window.Show();
        async Task Layout(string name, TopLevel? root = null)
        {
            await Task.Delay(100);
            Dispatcher.UIThread.RunJobs();
            if (folder == null) return;
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = (root ?? window).CaptureRenderedFrame()!;
            frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        }

        try
        {
            await Layout("empty");
            var empty = window.FindControl<Border>("EmptyDashboard")!;
            Assert.True(empty.IsVisible);
            Assert.InRange(empty.Bounds.Height, 180, 300);
            Assert.NotNull(window.FindControl<ThemeSurface>("DashboardPreview")!.ActiveTheme);
            var slot = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.DualSense)!;
            registry.Rename(slot.Id, "PlayStation 5");
            await Layout("ps-empty");
            Assert.InRange(empty.Bounds.Height, 180, 300);

            model.ClearActivity();
            model.ReportStatus("DualSense · Connected");
            model.ReportStatus("The controller is waiting for input. Open Devices and assign a keyboard or a gamepad to this controller.");
            model.ReportStatus("Profile saved");
            var button = window.FindControl<Button>("ActivityButton")!;
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            flyout.ShowAt(button);
            Dispatcher.UIThread.RunJobs();
            var content = Assert.IsType<StackPanel>(flyout.Content);
            await Layout("activity", TopLevel.GetTopLevel(content));
            var text = content.GetVisualDescendants().OfType<TextBlock>().ToList();
            var messages = model.RecentActivity.Select(entry => text.Single(t => t.Text == entry.Message)).ToList();
            Assert.Equal(3, messages.Count);
            var x = messages[0].TranslatePoint(default, content)!.Value.X;
            Assert.All(messages, message => Assert.Equal(x, message.TranslatePoint(default, content)!.Value.X));
            Assert.True(messages[1].Bounds.Height > messages[0].Bounds.Height);
            model.ClearActivity();
            await Layout("activity-clear", TopLevel.GetTopLevel(content));
            Assert.True(text.Single(t => t.Text == UiTextResources.Get("UiNoActivity")).IsVisible);
            flyout.Hide();

            model.OuterNavSelectedIndex = ShellViewModel.OuterNavProfiles;
            await Layout("profiles-empty");
            var panes = window.FindControl<Grid>("ProfilePanes")!;
            Assert.False(panes.Children[0].IsVisible);
            Assert.Equal(panes.Bounds.Width, panes.Children[1].Bounds.Width, 0);
            if (folder == null) return;
            await model.InitializeAsync();
            window.Width = 1440;
            window.Height = 900;
            model.OuterNavSelectedIndex = ShellViewModel.OuterNavProfiles;
            await Layout("profiles");
            model.MappingEditor.AddRuleCommand.Execute(null);
            await Layout("profiles-edit");
            model.OpenVirtualControllerCommand.Execute(slot.Id);
            await model.RefreshRuntimeAsync();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(350);
            await Layout("ps-settings");
            Assert.NotNull(model.SlotConfigurationController.ActiveTheme);
            model.OuterNavSelectedIndex = ShellViewModel.OuterNavDashboard;
            await Layout("ps-wide");
            services.GetRequiredService<ILocalizationService>().SetCulture("cs");
            window.Width = 900;
            window.Height = 600;
            await Layout("ps-cs");
            model.OpenVirtualControllerCommand.Execute(slot.Id);
            await Layout("ps-settings-cs");
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task DashboardShortcutsAndActivityRemainUsableAtCompactWidth() => Run(async services =>
    {
        var registry = services.GetRequiredService<SlotRegistry>();
        var slot = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        var model = services.GetRequiredService<ShellViewModel>();
        var window = services.GetRequiredService<ShellWindow>();
        window.DataContext = model;
        window.Width = 940;
        window.Show();
        try
        {
            await Task.Delay(100);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.FindControl<Border>("Sidebar")!.IsVisible);
            var enabled = registry.GetSlot(slot.Id)!.Enabled;
            var check = window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Command == model.ToggleOutputCommand);
            var position = check.TranslatePoint(new Point(10, check.Bounds.Height / 2), window)!.Value;
            window.MouseDown(position, MouseButton.Left);
            window.MouseUp(position, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(!enabled, check.IsChecked);
            Assert.Equal(!enabled, registry.GetSlot(slot.Id)!.Enabled);
            model.OpenSharedPlayCommand.Execute(slot.Id);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(slot.Id, model.SlotsPanel.SelectedSlot?.Id);
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.DataContext == model.SlotsPanel);
            Assert.Equal(tabs.ItemCount - 1, tabs.SelectedIndex);
            model.OpenVirtualControllerCommand.Execute(slot.Id);
            Assert.Equal(0, tabs.SelectedIndex);
            model.OuterNavSelectedIndex = ShellViewModel.OuterNavProfiles;
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.FindControl<Grid>("ProfilePanes")!.Children[1].IsVisible);
            for (var i = 0; i < 35; i++) model.ReportStatus($"event {i}");
            Assert.Equal(30, model.RecentActivity.Count);
            Assert.Equal("event 34", model.RecentActivity[0].Message);
            Assert.False(string.IsNullOrEmpty(model.RecentActivity[0].Time));
            var button = window.FindControl<Button>("ActivityButton")!;
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            flyout.ShowAt(button);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(model, Assert.IsType<StackPanel>(flyout.Content).DataContext);
            flyout.Hide();
            model.ClearActivity();
            Assert.Empty(model.RecentActivity);
            Assert.Empty(model.StatusText);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ObsLinksReachThisInstanceWhenThePreferredPortIsBusy() => Run(async services =>
    {
        using var busy = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Any, 0);
        busy.Start();
        var server = services.GetRequiredService<GameFlow.Infrastructure.Runtime.Web.WebControllerServer>();
        server.Port = ((System.Net.IPEndPoint)busy.LocalEndpoint).Port;
        var registry = services.GetRequiredService<SlotRegistry>();
        var slot = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        services.GetRequiredService<InputDeviceCatalog>().ReplaceDevices("test", [Pad("Pad")]);
        registry.AssignDevice(slot.Id, "Pad");
        var model = services.GetRequiredService<ShellViewModel>();
        var window = services.GetRequiredService<ShellWindow>();
        window.DataContext = model;
        window.Show();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await server.StartAsync(timeout.Token);
            while (!server.IsRunning) await Task.Delay(20, timeout.Token);
            Assert.True(server.UsesAlternatePort);
            Assert.Empty(server.PhoneLink(0));
            using var client = new HttpClient(new HttpClientHandler { UseProxy = false });
            foreach (var side in new[] { "Physical", "Virtual" })
            {
                Dispatcher.UIThread.RunJobs();
                var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == $"Copy{side}Overlay");
                button.BringIntoView();
                Dispatcher.UIThread.RunJobs();
                var position = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseDown(position, MouseButton.Left);
                window.MouseUp(position, MouseButton.Left);
                var expected = OverlayUrl.Build(server.LocalUrl, slot.Id, null, side == "Physical");
                var clipboard = window.Clipboard;
                Assert.NotNull(clipboard);
                var url = await clipboard.TryGetTextAsync();
                for (var attempt = 0; attempt < 50 && url != expected; attempt++)
                {
                    await Task.Delay(20, timeout.Token);
                    url = await clipboard.TryGetTextAsync();
                }
                Assert.Equal(expected, url);
                Assert.Equal(UiTextResources.Get("UiOverlayCopied"), model.StatusText);
                using var response = await client.GetAsync(url, timeout.Token);
                response.EnsureSuccessStatusCode();
                Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            }
        }
        finally
        {
            await server.StopAsync(CancellationToken.None);
            window.Close();
        }
    });

    [Fact]
    public Task SharedPlaySettingsRoundTrip() => Run(async services =>
    {
        var registry = services.GetRequiredService<SlotRegistry>();
        var slot = registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360)!;
        if (Environment.GetEnvironmentVariable("GAMEFLOW_SCREENSHOTS") != null) HostBuilderFactory.InstallBundledThemes();
        var model = services.GetRequiredService<ShellViewModel>();
        var panel = model.SlotsPanel;
        panel.SelectedSlot = panel.Slots.Single(row => row.Id == slot.Id);
        panel.SharingIndex = 1;
        Assert.Equal(SharingMode.Revote, registry.GetSlot(slot.Id)!.Sharing);
        if (Environment.GetEnvironmentVariable("GAMEFLOW_SCREENSHOTS") is not { } folder) return;
        await model.InitializeAsync();
        services.GetRequiredService<ILocalizationService>().SetCulture("en");
        registry.Rename(slot.Id, "Co-op");
        services.GetRequiredService<InputDeviceCatalog>().ReplaceDevices("test", [Pad("DualSense") with { VendorId = 0x054c, ProductId = 0x0ce6 }, Pad("Xbox Wireless Controller")]);
        registry.AssignDevice(slot.Id, "DualSense");
        registry.AssignDevice(slot.Id, "Xbox Wireless Controller");
        var window = services.GetRequiredService<ShellWindow>();
        window.DataContext = model;
        window.Show();
        window.Width = 1440;
        window.Height = 900;
        async Task Capture(string name)
        {
            await Task.Delay(350);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = window.CaptureRenderedFrame()!;
            frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        }
        try
        {
            var sample = new ControllerSnapshot { DeviceName = "DualSense", VendorId = 0x054c, ProductId = 0x0ce6 };
            services.GetRequiredService<SlotSnapshotStore>().Update(slot.Id, sample, sample);
            await model.RefreshRuntimeAsync();
            await Capture("dashboard");
            model.OuterNavSelectedIndex = 1;
            model.MappingEditor.AddRuleCommand.Execute(null);
            await Capture("mapping-editor");
            model.OuterNavSelectedIndex = 2;
            model.DevicesPanel.SelectedDevice = model.DevicesPanel.Devices.First();
            await Capture("devices");
            model.OpenSharedPlayCommand.Execute(slot.Id);
            await Task.Delay(200);
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.DataContext == panel);
            Assert.Equal(tabs.ItemCount - 1, tabs.SelectedIndex);
            await Capture("shared-play");
            window.Width = 940;
            window.Height = 650;
            services.GetRequiredService<ILocalizationService>().SetCulture("de");
            model.OuterNavSelectedIndex = ShellViewModel.OuterNavDashboard;
            await Capture("compact-de");
            model.OuterNavSelectedIndex = ShellViewModel.OuterNavProfiles;
            await Capture("profiles-de");
        }
        finally { window.Close(); }
    });

    [Fact]
    public void ControllerHoverFollowsTriggerTravel()
    {
        var document = new ThemeDocument
        {
            Children = [new SliderNode
            {
                InputY = FleeParser.Parse("triggers:l:analog * 18"),
                Children = [new ImageNode { Width = 60, Height = 50 }]
            }]
        };
        var symbols = new ControllerStateSymbols().UpdateSnapshot(new ControllerSnapshot { LeftTrigger = 1 });
        Assert.Null(ThemeHitTester.TryHit(document, 30, 5, symbols));
        var hit = ThemeHitTester.TryHit(document, 30, 60, symbols);
        Assert.Equal("LeftTrigger.Button", hit?.ElementId);
        Assert.Equal(18, hit!.Bounds.Y);
    }

    [Fact]
    public Task ControllerHoverTracksArtworkInsideScrolledPanels() => Run(async _ =>
    {
        var folder = Environment.GetEnvironmentVariable("GAMEFLOW_DATA_DIRECTORY")!;
        using (var icon = new RenderTargetBitmap(new PixelSize(100, 80)))
        {
            using (var context = icon.CreateDrawingContext())
                context.FillRectangle(Avalonia.Media.Brushes.White, new Rect(10, 10, 60, 60));
            icon.Save(Path.Combine(folder, "button.png"), new PngBitmapEncoderOptions());
        }
        var document = new ThemeDocument
        {
            BaseDirectory = folder,
            Width = 800,
            Height = 400,
            Children = [new ShowHideNode
            {
                Input = FleeParser.Parse("quad_right:s"),
                Children =
                [
                    new ImageNode { X = 600, Y = 140, Width = 100, Height = 80, ImagePath = "button.png" },
                    new ImageNode { X = 250, Y = 140, Width = 100, Height = 80, ImagePath = "button.png" }
                ]
            }]
        };
        var surface = new ThemeSurface
        {
            ActiveTheme = new InstalledTheme("hover", "Hover", folder, document, ControllerVisualStyle.Xbox360),
            Margin = new Thickness(53, 146, 26, 200),
            Height = 259
        };
        var scroll = new ScrollViewer { Content = surface };
        var window = new Window { Width = 650, Height = 389, Content = scroll, Background = Avalonia.Media.Brushes.Black };
        window.Show();
        try
        {
            string? clicked = null;
            surface.Clicked += (_, e) => clicked = e.ElementId;
            foreach (var (width, offset, delta) in new[] { (650, 73, 240), (650, 73, -110), (498, 110, 240), (861, 29, 240) })
            {
                window.Width = width;
                scroll.Offset = new Vector(0, offset);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                var scale = Math.Min(surface.Bounds.Width / 800, surface.Bounds.Height / 400);
                var center = surface.TranslatePoint(new Point(surface.Bounds.Width / 2 + scale * delta,
                    surface.Bounds.Height / 2 - scale * 20), window)!.Value;
                window.MouseMove(center);
                await Task.Delay(150);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = window.CaptureRenderedFrame()!;
                var pixels = new byte[frame.PixelSize.Width * frame.PixelSize.Height * 4];
                var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
                try { frame.CopyPixels(default, handle.AddrOfPinnedObject(), pixels.Length, frame.PixelSize.Width * 4); }
                finally { handle.Free(); }
                var count = 0;
                for (var i = 0; i < pixels.Length; i += 4)
                {
                    if (pixels[i + 1] < 60 || Math.Abs(pixels[i] - pixels[i + 2]) < 70) continue;
                    var x = i / 4 % frame.PixelSize.Width;
                    var y = i / 4 / frame.PixelSize.Width;
                    Assert.InRange(Math.Abs(x - center.X), 0, 30 * scale + 2);
                    Assert.InRange(Math.Abs(y - center.Y), 0, 30 * scale + 2);
                    count++;
                }
                Assert.InRange(count, (int)Math.Pow(60 * scale - 3, 2), (int)Math.Pow(60 * scale + 3, 2));
                if (width == 861)
                {
                    // The sprite has a transparent right margin inside its rectangular bounds.
                    window.MouseMove(center + new Vector(scale * 48, 0));
                    Assert.Equal(Cursor.Default, surface.Cursor);
                    var transparent = center + new Vector(scale * 48, 0);
                    window.MouseDown(transparent, MouseButton.Left);
                    window.MouseUp(transparent, MouseButton.Left);
                    Assert.Null(clicked);
                    window.MouseMove(center);
                    window.MouseDown(center, MouseButton.Left);
                    window.MouseUp(center, MouseButton.Left);
                    Assert.Equal("South", clicked);
                    Assert.NotEqual(Cursor.Default, surface.Cursor);
                    scroll.Offset = new Vector(0, offset + 75);
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Assert.Equal(Cursor.Default, surface.Cursor);
                }
            }
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ControllerArtworkUpdatesOnTheNextDisplayFrame() => Run(_ =>
    {
        var model = new ControllerVisualStateViewModel(_ => { }) { ThemeRegistry = new ThemeRegistry() };
        model.Update("test", "Output", ControllerSnapshot.Empty(), ControllerVisualStyle.PlayStation5);
        var view = new ControllerSurface { DataContext = model };
        var window = new Window { Width = 500, Height = 400, Content = view };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            model.SelectedThemeVariant = new InstalledTheme("frame-test", "Frame test", "", new ThemeDocument
            {
                Width = 100,
                Height = 100,
                Children = [new PBarNode
                {
                    Input = FleeParser.Parse("quad_right:s"),
                    Width = 100,
                    Height = 100,
                    Foreground = "FFFF00FF",
                }],
            }, ControllerVisualStyle.PlayStation5);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            var surface = view.FindControl<ThemeSurface>("ThemedSurface")!;
            var before = ReadSurfacePixel(surface);
            var buttons = ButtonMask.Empty;
            buttons[ButtonId.South] = true;

            model.Update("test", "Output", ControllerSnapshot.Empty() with { Buttons = buttons }, ControllerVisualStyle.PlayStation5);
            var after = ReadSurfacePixel(surface);

            Assert.NotEqual(before, after);
            Assert.Equal(0xFFFF00FFu, after);
        }
        finally { window.Close(); }
        return Task.CompletedTask;
    });

    /// <summary>Reads one rendered BGRA pixel without an asynchronous timer wait.</summary>
    private static uint ReadSurfacePixel(ThemeSurface surface)
    {
        var size = new PixelSize((int)surface.Bounds.Width, (int)surface.Bounds.Height);
        using var frame = new RenderTargetBitmap(size);
        using (var context = frame.CreateDrawingContext()) { surface.Render(context); }
        var point = new Point(size.Width / 2, size.Height / 2);
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(4);
        try
        {
            frame.CopyPixels(new PixelRect((int)point.X, (int)point.Y, 1, 1), buffer, 4, 4);
            return unchecked((uint)System.Runtime.InteropServices.Marshal.ReadInt32(buffer));
        }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer); }
    }

    private async Task Run(Func<IServiceProvider, Task> action)
    {
        Environment.SetEnvironmentVariable("GAMEFLOW_DATA_DIRECTORY",
            Path.Combine(Path.GetTempPath(), "gameflow-ui-test-" + Guid.NewGuid().ToString("N")));
        await fixture.Session.Dispatch(async () =>
        {
            var host = HostBuilderFactory.Create([]).Build();
            await host.Services.GetRequiredService<IUserSettingsService>().InitializeAsync();
            var localizer = host.Services.GetRequiredService<ILocalizationService>();
            localizer.SetCulture("en");
            UiTextResources.Attach(localizer);
            KeyboardMouseLegend.Attach(host.Services.GetRequiredService<KeyboardMouseMapStore>());
            try { await action(host.Services); }
            finally
            {
                UiTextResources.Detach();
                KeyboardMouseLegend.Detach();
                await Task.Run(host.Dispose).WaitAsync(TimeSpan.FromSeconds(10));
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public Task EmptySelectionDoesNotSelectTheFirstController() => Run(services =>
    {
        var catalog = services.GetRequiredService<InputDeviceCatalog>();
        catalog.ReplaceDevices("test", [Pad("one"), Pad("two"), Pad("three")]);
        var devices = services.GetRequiredService<DevicesViewModel>();
        devices.SelectedDevice = devices.Devices.Single(device => device.Id == "two");
        var selected = new List<string?>();
        catalog.Updated += (_, _) => selected.Add(catalog.SelectedDeviceId);
        devices.SelectedDevice = null;
        devices.SelectedDevice = devices.Devices.Single(device => device.Id == "three");
        Assert.DoesNotContain("one", selected);
        Assert.Equal("three", catalog.SelectedDeviceId);
        return Task.CompletedTask;
    });

    [Fact]
    public Task SetupAtCapacityAllowsRetryWithoutReportingSuccess() => Run(services =>
    {
        var registry = services.GetRequiredService<SlotRegistry>();
        while (registry.CanCreate)
            Assert.NotNull(registry.CreateSlot(GameFlow.Infrastructure.Runtime.Templates.VirtualControllerKind.Xbox360));
        services.GetRequiredService<InputDeviceCatalog>().ReplaceDevices("test", [Pad("Pad")]);
        using var setup = services.GetRequiredService<SetupWalkthroughViewModel>();
        setup.NextCommand.Execute(null);
        setup.SelectedInputs.Add(setup.DetectedDevices.Single());
        for (var i = 0; i < 4; i++) setup.NextCommand.Execute(null);
        Assert.True(setup.IsReviewStep);
        Assert.False(setup.SetupSucceeded);
        Assert.True(setup.BackCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public Task SetupAssignsTheSelectedMiceAndLeavesOtherInputsUnassigned() => Run(services =>
    {
        var catalog = services.GetRequiredService<InputDeviceCatalog>();
        catalog.ReplaceDevices("test", [Input("keyboard", DeviceCategory.Keyboard), Input("mouse-1", DeviceCategory.Mouse), Input("mouse-2", DeviceCategory.Mouse)]);
        using var setup = services.GetRequiredService<SetupWalkthroughViewModel>();
        setup.NextCommand.Execute(null);
        Assert.False(setup.NextCommand.CanExecute(null));
        var window = new SetupWalkthroughWindow { DataContext = setup };
        window.Show();
        var list = window.FindControl<ListBox>("InputDevicesList")!;
        list.SelectedItems!.Add(setup.DetectedDevices.Single(device => device.Id == "mouse-1"));
        list.SelectedItems.Add(setup.DetectedDevices.Single(device => device.Id == "mouse-2"));
        Assert.Equal(2, setup.SelectedInputs.Count);
        Assert.True(setup.NextCommand.CanExecute(null));
        setup.NextCommand.Execute(null);
        Assert.True(setup.IsKeyboardMouseStep);
        setup.NextCommand.Execute(null);
        setup.NextCommand.Execute(null);
        setup.NextCommand.Execute(null);
        Assert.True(setup.SetupSucceeded);
        Assert.False(setup.BackCommand.CanExecute(null));
        var slot = services.GetRequiredService<SlotRegistry>().GetSlot(setup.CreatedSlotId!);
        Assert.NotNull(slot);
        Assert.Equal(["mouse-1", "mouse-2"], slot.InputDeviceIds.Order().ToArray());
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task RulePickerKeepsAUsableWidth() => Run(_ =>
    {
        var view = new MappingEditorView { DataContext = new MappingEditorViewModel(NullLogger<MappingEditorViewModel>.Instance) };
        var window = new Window { Width = 900, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var picker = view.FindControl<ComboBox>("RuleKindPicker")!;
        var model = (MappingEditorViewModel)view.DataContext!;
        var add = view.GetVisualDescendants().OfType<Button>().Single(b => b.Command == model.AddRuleCommand);
        Assert.True(picker.Bounds.Width >= 200, $"Rule picker width: {picker.Bounds.Width}");
        Assert.True(picker.TranslatePoint(new Point(picker.Bounds.Width, 0), view)!.Value.X <
                    add.TranslatePoint(default, view)!.Value.X);
        model.AddRuleCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(picker.Bounds.Width >= 200);
        Assert.True(picker.TranslatePoint(new Point(0, picker.Bounds.Height), view)!.Value.Y <
                    add.TranslatePoint(default, view)!.Value.Y);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task SkinPickerDoesNotOpenControllerTuning() => Run(_ =>
    {
        HostBuilderFactory.InstallBundledThemes();
        var registry = new ThemeRegistry(); registry.Refresh();
        var model = new ControllerVisualStateViewModel(_ => { }) { ThemeRegistry = registry };
        model.SetPanelKind(false);
        model.Update("test:virtual", "Virtual output", new ControllerSnapshot(), ControllerVisualStyle.PlayStation5);
        var opens = 0; model.EditRequested += (_, _) => opens++;
        var view = new ControllerSurface { DataContext = model };
        var window = new Window { Width = 600, Height = 450, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        var picker = view.GetVisualDescendants().OfType<ComboBox>().Single();
        var point = picker.TranslatePoint(new Point(picker.Bounds.Width / 2, picker.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
        Assert.Equal(0, opens);
        Assert.True(picker.IsDropDownOpen);
        picker.IsDropDownOpen = false;
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task ClickingAKeyKeepsItsDeviceAndCanBindNumpadEnter() => Run(services =>
    {
        services.GetRequiredService<InputDeviceCatalog>().ReplaceDevices("test", [Input("keyboard-2", DeviceCategory.Keyboard)]);
        var model = new ControllerVisualStateViewModel(_ => { });
        model.SetInputDeviceIds("keyboard-2", null);
        KeyboardMouseMapRequest? request = null;
        model.InputMappingRequested += (_, value) => request = value;
        var view = new KeyboardSurface { DataContext = model };
        var window = new Window { Width = 850, Height = 350, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        var cap = view.GetVisualDescendants().OfType<Border>().Single(control => control.Tag is int key && key == KeyboardVirtualKeys.NumpadEnter);
        var point = cap.TranslatePoint(new Point(cap.Bounds.Width / 2, cap.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
        Assert.NotNull(request);
        Assert.Equal("keyboard-2", request.DeviceId);
        Assert.Equal(KeyboardVirtualKeys.NumpadEnter, request.Key);
        using var editor = services.GetRequiredService<KeyboardMouseMapEditorViewModel>();
        editor.SelectDevice(request.DeviceId);
        editor.PrepareInput(request.Key, request.Mouse);
        editor.Rows.Single(row => row.Action == GamepadAction.South).AddCommand.Execute(null);
        var store = services.GetRequiredService<KeyboardMouseMapStore>();
        Assert.Contains(store.CurrentFor("keyboard-2").Bindings, binding => binding.Key == KeyboardVirtualKeys.NumpadEnter && binding.Action == GamepadAction.South);
        Assert.DoesNotContain(store.Current.Bindings, binding => binding.Key == KeyboardVirtualKeys.NumpadEnter);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task ClickingWheelUpRequestsThatMouseAndDirection() => Run(_ =>
    {
        var model = new ControllerVisualStateViewModel(_ => { });
        model.SetInputDeviceIds(null, "mouse-2");
        KeyboardMouseMapRequest? request = null;
        model.InputMappingRequested += (_, value) => request = value;
        var view = new MouseSurface { DataContext = model };
        var window = new Window { Width = 500, Height = 350, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        var button = view.GetVisualDescendants().OfType<Border>().Single(control => control.Tag as string == "WheelUp");
        var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
        Assert.NotNull(request);
        Assert.Equal("mouse-2", request.DeviceId);
        Assert.Equal(MouseInput.WheelUp, request.Mouse);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task OpenPickersAndNativeOverlayFollowEverySupportedLanguage() => Run(services =>
    {
        var localizer = services.GetRequiredService<ILocalizationService>();
        using var editor = services.GetRequiredService<KeyboardMouseMapEditorViewModel>();
        var button = new ButtonIdOption(ButtonId.South);
        var mode = new RuleModeOption(RuleMode.Modify);
        var kind = new RuleKindOption(RuleKind.ButtonAutofire, "#ffffff");
        var buttonText = new TextBlock { DataContext = button };
        buttonText.Bind(TextBlock.TextProperty, new Binding(nameof(ButtonIdOption.Label)));
        var kindText = new TextBlock { DataContext = kind };
        kindText.Bind(TextBlock.TextProperty, new Binding(nameof(RuleKindOption.Label)));
        var mapText = new TextBlock { DataContext = editor.Rows.Single(row => row.Action == GamepadAction.LeftStickWalk) };
        mapText.Bind(TextBlock.TextProperty, new Binding(nameof(KeyboardMouseActionRow.Label)));
        var window = new Window { Content = new StackPanel { Children = { buttonText, kindText, mapText } } };
        window.Show();
        var model = new ControllerVisualStateViewModel(_ => { });
        model.Update("keyboard", "input", new ControllerSnapshot(), ControllerVisualStyle.KeyboardMouse);
        var choices = new OverlayThemeChoices();
        using var panel = new DashboardControllerPanelViewModel("slot", "test", model,
            new ControllerVisualStateViewModel(_ => { }), "", choices);
        foreach (var language in localizer.SupportedLanguages)
        {
            localizer.SetCulture(language.Code);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(localizer["ButtonId.South"], buttonText.Text);
            Assert.Equal(localizer["RuleKindButtonAutofireLabel"], kindText.Text);
            Assert.Equal(kindText.Text, MappingRuleViewModel.CreateDefault(RuleKind.ButtonAutofire).Name);
            Assert.Equal(localizer["GamepadAction.LeftStickWalk"], mapText.Text);
            Assert.Equal(localizer["RuleMode.Modify"], mode.Label);
            Assert.Equal(localizer["InputMapDefaults"], editor.Devices[0].Label);
            Assert.Equal(localizer["MotionCaption.RightStick"], choices.GetInput("slot", true)!.InputSurface!.Elements.Single(item => item.Kind == "label").Label);
            Assert.All(Enum.GetValues<ButtonId>(), value => Assert.DoesNotContain("ButtonId.", UiTextResources.EnumValue(value)));
            Assert.All(Enum.GetValues<GamepadAction>(), value => Assert.DoesNotContain("GamepadAction.", UiTextResources.EnumValue(value)));
        }
        localizer.SetCulture("cs");
        Assert.Equal("Dolní (A / ×)", buttonText.Text);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task InstallationContentWorksWithoutTheSourceTree() => Run(services =>
    {
        var translations = services.GetRequiredService<ILocalizationService>();
        var labels = new HashSet<string>();
        foreach (var language in translations.SupportedLanguages)
        {
            translations.SetCulture(language.Code);
            var label = UiTextResources.Get("UiSharedPlay");
            Assert.NotEqual("UiSharedPlay", label);
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.True(labels.Add(label), $"Missing translation for {language.Code}");
        }
        var config = services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        Assert.Equal("GameFlow-UpdateChecker", config["Runtime:Updates:UserAgent"]);
        // Reproduce desktop startup, where OBS has already requested the
        // shared registry before any themes exist in the new data directory.
        var registry = services.GetRequiredService<ThemeRegistry>();
        Assert.Same(ThemeRegistry.Shared, registry);
        registry.Refresh();
        Assert.Empty(registry.Themes);
        Assert.True(HostBuilderFactory.InstallBundledThemes() > 0);
        var theme = Path.Combine(AppPaths.ThemesDirectory, "dualsense-default", "Cosmic Red", "theme.json");
        Assert.True(File.Exists(theme));
        Assert.Contains(registry.Themes, item => item.DirectoryPath == Path.GetDirectoryName(theme));
        Assert.Contains(registry.Themes, item => item.Id == "xbox-360-default");
        File.AppendAllText(theme, " ");
        var edited = File.ReadAllText(theme);
        Assert.Equal(0, HostBuilderFactory.InstallBundledThemes());
        Assert.Equal(edited, File.ReadAllText(theme));
        return Task.CompletedTask;
    });

    /// <summary>Checks live status text in each supported language.</summary>
    [Fact]
    public Task StatusAndControlTextFollowsEverySupportedLanguageAsync() => Run(services =>
    {
        var localizer = services.GetRequiredService<ILocalizationService>();
        var device = new DeviceRowViewModel(Pad("battery") with
        {
            BatteryPercentage = 42,
            BatteryState = DeviceBatteryState.Charging
        });
        var model = new ControllerVisualStateViewModel(_ => { });
        var connection = new TextBlock { DataContext = model };
        connection.Bind(TextBlock.TextProperty, new Binding(nameof(ControllerVisualStateViewModel.ConnectionLabel)));

        foreach (var language in localizer.SupportedLanguages)
        {
            localizer.SetCulture(language.Code);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(string.Format(localizer["UiBatteryCharging"], 42), device.BatteryStatusText);
            Assert.Equal(localizer["UiIdle"], connection.Text);
            Assert.False(model.IsConnected);
            Assert.Equal(localizer["UiLeftTriggerAnalog"], ControlRuleMatcher.GetTitle("physical:LeftTrigger.Analog"));
            var rule = MappingRuleViewModel.CreateDefault(RuleKind.StickThreshold);
            Assert.Equal(ControlRuleMatcher.CreateEntry(rule.ToRule()).Value, rule.SummaryText);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task BackgroundRequestsUseTheSelectedLanguageAfterTheirContextWasCaptured() => Run(async services =>
    {
        var localizer = services.GetRequiredService<ILocalizationService>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = Task.Run(async () =>
        {
            await release.Task;
            return localizer["ButtonId.South"];
        });
        localizer.SetCulture("cs");
        release.SetResult();
        Assert.Equal("Dolní (A / ×)", await request.WaitAsync(TimeSpan.FromSeconds(5)));
    });

    /// <summary>Checks every embedded prompt through the same converter as the mapping picker.</summary>
    [Fact]
    public Task ImportedButtonAndControllerImagesDecodeAndRemainCachedAsync() => Run(_ =>
    {
        using var converter = new InputAssetImageConverter();
        foreach (var button in Enum.GetValues<ButtonId>().Where(button => button != ButtonId.None))
        {
            var image = converter.Convert(button, typeof(Bitmap), null, System.Globalization.CultureInfo.InvariantCulture);

            Assert.IsType<Bitmap>(image);
            Assert.Same(image, converter.Convert(button, typeof(Bitmap), null, System.Globalization.CultureInfo.InvariantCulture));
        }

        foreach (var style in Enum.GetValues<ControllerVisualStyle>())
        {
            Assert.IsType<Bitmap>(converter.Convert(style, typeof(Bitmap), null, System.Globalization.CultureInfo.InvariantCulture));
        }

        return Task.CompletedTask;
    });

    /// <summary>Checks that every imported vector has a usable embedded raster image.</summary>
    [Fact]
    public Task ImportedAssetManifestResolvesEveryEmbeddedImageAsync() => Run(_ =>
    {
        using var manifestStream = AssetLoader.Open(new Uri("avares://GameFlow/Assets/InputAssets/manifest.json"));
        using var manifest = System.Text.Json.JsonDocument.Parse(manifestStream);
        Assert.Equal(243, manifest.RootElement.GetArrayLength());

        foreach (var entry in manifest.RootElement.EnumerateArray())
        {
            using var stream = AssetLoader.Open(new Uri("avares://GameFlow/Assets/InputAssets/" + entry.GetProperty("resource").GetString()));
            using var image = new Bitmap(stream);

            Assert.True(image.PixelSize.Width > 0);
            Assert.True(image.PixelSize.Height > 0);
            Assert.Equal(64, entry.GetProperty("sha256").GetString()!.Length);
        }

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(1f, 1f)]
    [InlineData(-4f, 9f)]
    public Task TouchMarkersAtPhysicalEdgesStayInsideTheTouchpad(float x, float y) => Run(async _ =>
    {
        var document = new ThemeDocument
        {
            Width = 400,
            Height = 300,
            Children = [new ShowHideNode
            {
                Input = FleeParser.Parse("touch_center:click"),
                Children = [new ImageNode { X = 100, Y = 50, Width = 80, Height = 40 }]
            }]
        };
        var surface = new ThemeSurface
        {
            ActiveTheme = new InstalledTheme("edge-" + x + "-" + y, "edge", "", document, ControllerVisualStyle.PlayStation5)
        };
        var window = new Window { Width = 400, Height = 300, Content = surface, Background = Avalonia.Media.Brushes.Black };
        window.Show();
        surface.UpdateState(new ControllerSnapshot().WithTouchContacts([new TouchContact(0, x, y)]));
        await Task.Delay(100);
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        var size = frame.PixelSize;
        Assert.Equal(new PixelSize(400, 300), size);
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(size.Width * size.Height * 4);
        try
        {
            frame.CopyPixels(new PixelRect(0, 0, size.Width, size.Height), buffer, size.Width * size.Height * 4, size.Width * 4);
            var bytes = new byte[size.Width * size.Height * 4];
            System.Runtime.InteropServices.Marshal.Copy(buffer, bytes, 0, bytes.Length);
            var outside = 0;
            var inside = 0;
            for (var py = 0; py < size.Height; py++)
            {
                for (var px = 0; px < size.Width; px++)
                {
                    var offset = (py * size.Width + px) * 4;
                    if (bytes[offset] == 0 && bytes[offset + 1] == 0 && bytes[offset + 2] == 0) { continue; }
                    if (px >= 100 && px < 180 && py >= 50 && py < 90) { inside++; }
                    else { outside++; }
                }
            }
            Assert.Equal(0, outside);
            Assert.True(inside > 0, "The edge contact must still be visible within the pad.");
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
            window.Close();
        }
    });

    private static InputDeviceInfo Pad(string id) => new(id, id, IsConnected: true, IsGamepad: true, Category: DeviceCategory.Gamepad);
    private static InputDeviceInfo Input(string id, DeviceCategory category) => new(id, id, IsConnected: true, Category: category);
}

public sealed class UiFixture : IAsyncLifetime
{
    public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(UiBootstrap));
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public ValueTask DisposeAsync() => Session.DisposeAsync();
}

public static class UiBootstrap
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<GameFlow.App.App>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
