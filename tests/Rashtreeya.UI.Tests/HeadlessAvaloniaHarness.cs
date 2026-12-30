// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Rashtreeya.UI;
using SkiaSharp;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Rashtreeya.UI.Tests;

public static class HeadlessAvaloniaHarness
{
    private static readonly object Gate = new();
    private static readonly BlockingCollection<Action> WorkQueue = new();
    private static readonly ManualResetEventSlim InitializedEvent = new(false);
    private static Exception? _initException;
    private static bool _started;
    private static int _uiThreadId = -1;

    public static void EnsureInitialized()
    {
        if (!_started)
        {
            lock (Gate)
            {
                if (!_started)
                {
                    _started = true;
                    var thread = new Thread(UiThreadLoop)
                    {
                        Name = "RashtreeyaHeadlessUiThread",
                        IsBackground = true,
                    };
                    thread.Start();
                }
            }
        }

        InitializedEvent.Wait();
        if (_initException is not null)
            ExceptionDispatchInfo.Throw(_initException);
    }

    private static void UiThreadLoop()
    {
        _uiThreadId = Environment.CurrentManagedThreadId;
        try
        {
            AppBuilder.Configure<RashtreeyaApp>()
                .WithInterFont()
                .UseSkia()
                .UseHarfBuzz()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions
                {
                    UseHeadlessDrawing = false,
                })
                .SetupWithoutStarting();
        }
        catch (Exception ex)
        {
            _initException = ex;
            InitializedEvent.Set();
            return;
        }

        InitializedEvent.Set();

        foreach (var work in WorkQueue.GetConsumingEnumerable())
        {
            work();
        }
    }

    public static void RunOnUiThread(Action action)
    {
        RunOnUiThread(() =>
        {
            action();
            return true;
        });
    }

    public static T RunOnUiThread<T>(Func<T> func)
    {
        EnsureInitialized();

        if (Environment.CurrentManagedThreadId == _uiThreadId)
            return func();

        T result = default!;
        Exception? failure = null;
        using var done = new ManualResetEventSlim(false);

        WorkQueue.Add(() =>
        {
            try
            {
                result = func();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                done.Set();
            }
        });

        done.Wait();
        if (failure is not null)
            ExceptionDispatchInfo.Throw(failure);

        return result;
    }

    public static SKBitmap RenderRetina2xToPng(
        Control content,
        int widthDips,
        int heightDips,
        ThemeVariant theme,
        string outputPngPath)
    {
        return RunOnUiThread(() =>
        {
            if (Application.Current is not null)
                Application.Current.RequestedThemeVariant = theme;

            var pixelWidth = widthDips * 2;
            var pixelHeight = heightDips * 2;

            var frameBorder = new Border
            {
                Width = widthDips,
                Height = heightDips,
                ClipToBounds = true,
                Child = content,
            };

            var hostRoot = new Viewbox
            {
                Width = pixelWidth,
                Height = pixelHeight,
                Stretch = Avalonia.Media.Stretch.Uniform,
                Child = frameBorder,
            };

            var window = new Window
            {
                Width = pixelWidth,
                Height = pixelHeight,
                RequestedThemeVariant = theme,
                Content = hostRoot,
            };

            try
            {
                window.Show();
                window.Measure(new Size(pixelWidth, pixelHeight));
                window.Arrange(new Rect(0, 0, pixelWidth, pixelHeight));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                using var rtb = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight), new Vector(96, 96));
                rtb.Render(window);

                var dir = Path.GetDirectoryName(outputPngPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

#pragma warning disable CS0618
                using (var fs = File.Create(outputPngPath))
                    rtb.Save(fs);
#pragma warning restore CS0618

                using var stream = File.OpenRead(outputPngPath);
                var decoded = SKBitmap.Decode(stream);
                Assert.NotNull(decoded);
                Assert.Equal(pixelWidth, decoded.Width);
                Assert.Equal(pixelHeight, decoded.Height);
                return decoded;
            }
            finally
            {
                frameBorder.Child = null;
                hostRoot.Child = null;
                window.Content = null;
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }
}
