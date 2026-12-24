using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;

namespace SSHminator.App.Services;

public static class SharedWebViewEnvironment
{
    private static readonly object LockObj = new();
    private static Task<CoreWebView2Environment>? _environmentTask;
    private static bool _assetsExtracted;

    public static Task<CoreWebView2Environment> GetAsync()
    {
        lock (LockObj)
        {
            if (_environmentTask is { IsFaulted: false, IsCanceled: false })
                return _environmentTask;

            _environmentTask = CoreWebView2Environment.CreateAsync(
                userDataFolder: PortablePaths.WebView2DataDirectory);
            return _environmentTask;
        }
    }

    public static string EnsureAssetsExtracted()
    {
        var dir = Path.Combine(PortablePaths.DataDirectory, "terminal-assets");
        if (_assetsExtracted)
            return dir;

        lock (LockObj)
        {
            if (_assetsExtracted)
                return dir;

            Directory.CreateDirectory(dir);
            var asm = Assembly.GetExecutingAssembly();

            ExtractAsset(asm, "SSHminator.App.Assets.terminal.html", Path.Combine(dir, "terminal.html"), alwaysOverwrite: true);
            ExtractAsset(asm, "SSHminator.App.Assets.xterm.js", Path.Combine(dir, "xterm.js"), alwaysOverwrite: false);
            ExtractAsset(asm, "SSHminator.App.Assets.xterm.css", Path.Combine(dir, "xterm.css"), alwaysOverwrite: false);
            ExtractAsset(asm, "SSHminator.App.Assets.addon-fit.js", Path.Combine(dir, "addon-fit.js"), alwaysOverwrite: false);

            _assetsExtracted = true;
            return dir;
        }
    }

    private static void ExtractAsset(Assembly asm, string resourceName, string destination, bool alwaysOverwrite)
    {
        if (!alwaysOverwrite && File.Exists(destination))
            return;

        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream == null)
            throw new InvalidOperationException($"Recurso embebido no encontrado: {resourceName}");

        using var fs = File.Create(destination);
        stream.CopyTo(fs);
    }
}
