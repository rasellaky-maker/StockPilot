using System;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Platform;

namespace StockPilot.Desktop.Services;

/// <summary>
/// Sets the macOS Dock icon at runtime. Avalonia's Window.Icon only covers Windows/Linux;
/// on macOS the Dock shows the .app bundle icon, which is missing when starting with `dotnet run`.
/// </summary>
public static class AppIcon
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr SendData(IntPtr receiver, IntPtr selector, byte[] bytes, nuint length);

    public static void ApplyDockIcon()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        try
        {
            using var stream = AssetLoader.Open(
                new Uri("avares://StockPilot.Desktop/img/app_icon.png"));
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            var bytes = ms.ToArray();

            var data = SendData(objc_getClass("NSData"), sel_registerName("dataWithBytes:length:"),
                bytes, (nuint)bytes.Length);
            var image = Send(Send(objc_getClass("NSImage"), sel_registerName("alloc")),
                sel_registerName("initWithData:"), data);
            var app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
            Send(app, sel_registerName("setApplicationIconImage:"), image);
        }
        catch
        {
            // purely cosmetic - never crash the app because of the icon
        }
    }
}
