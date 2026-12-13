using System.Windows;

namespace Mecari.Sample.Wpf;

public partial class App : Application
{
    /// <summary><c>--models &lt;dir&gt;</c> (or <c>--models=&lt;dir&gt;</c>) from the command line, if given.</summary>
    public static string? ModelsArgument { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        for (int i = 0; i < e.Args.Length; i++)
        {
            string arg = e.Args[i];
            if (arg.StartsWith("--models=", StringComparison.Ordinal)) ModelsArgument = arg["--models=".Length..];
            else if (arg == "--models" && i + 1 < e.Args.Length) ModelsArgument = e.Args[++i];
        }
        base.OnStartup(e);
    }
}
