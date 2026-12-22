using System.Runtime.InteropServices;
using Avalonia;
using X12Explorer.Core;
using X12Explorer.Core.Desktop;
using X12Explorer.Mcp;

namespace X12Explorer;

internal static class Program
{
    /// <summary>"2.1.0", from the Version in Directory.Build.props.</summary>
    public static string Version =>
        typeof(Program).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    /// <summary>
    /// Starts the explorer. With <c>--mcp</c> it opens no window: it serves the Model Context Protocol on stdio for an
    /// AI agent instead, reading the X12 files in one folder (see <see cref="McpCommandLine"/>). With
    /// <c>--deidentify INPUT OUTPUT</c> it writes de-identified copies and exits (see <see cref="DeidentifyCommand"/>).
    /// <c>--version</c> prints the version, and <c>install-desktop</c> puts it in a Linux app launcher.
    /// </summary>
    [STAThread]
    public static int Main(string[] args)
    {
        // Lets a build check that a packed program starts (the macOS one is run on the Mac runner).
        if (args is ["--version" or "-v"])
        {
            if (OperatingSystem.IsWindows())
                AttachConsole(-1);
            Console.WriteLine($"X12Explorer {Version}");
            return 0;
        }

        // Linux: put X12 Explorer in the app launcher, with its icon (or take it out).
        if (DesktopEntry.IsCommand(args))
            return DesktopCommand(args[0].ToLowerInvariant());

        if (DeidentifyCommand.Wanted(args))
            return DeidentifyCommand.Run(args, Console.Out, Console.Error);
        if (McpCommandLine.Wanted(args))
            return McpCommandLine.RunAsync(args, Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.Error)
                .GetAwaiter().GetResult();

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();

    private static int DesktopCommand(string command)
    {
        // A GUI program: borrow the console it was started from.
        if (OperatingSystem.IsWindows())
            AttachConsole(-1);

        if (!OperatingSystem.IsLinux())
        {
            Console.Error.WriteLine($"{command} is for Linux desktops; on Windows and macOS the app has its icon already.");
            return 2;
        }

        var dataHome = DesktopEntry.DataHome(
            Environment.GetEnvironmentVariable("XDG_DATA_HOME"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        try
        {
            if (command == DesktopEntry.UninstallCommand)
            {
                var removed = DesktopEntry.Uninstall(dataHome);
                Console.WriteLine(removed.Count == 0
                    ? "There was no desktop entry to remove."
                    : "Removed " + string.Join(" and ", removed) + ".");
                return 0;
            }

            if (Environment.ProcessPath is not { } executable)
            {
                Console.Error.WriteLine("Can't tell where this program is, so there's nothing to point the entry at.");
                return 1;
            }

            using var png = typeof(Program).Assembly.GetManifestResourceStream("AppIcon.png")!;
            using var bytes = new MemoryStream();
            png.CopyTo(bytes);
            var written = DesktopEntry.Install(dataHome, executable, bytes.ToArray());
            Console.WriteLine(
                $"X12 Explorer is in the app launcher now ({written[0]}), with its icon. If you move the program, run install-desktop again.");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var verb = command == DesktopEntry.UninstallCommand ? "remove" : "write";
            Console.Error.WriteLine($"Couldn't {verb} the desktop entry: {ex.Message}");
            return 1;
        }
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(int processId);
}
