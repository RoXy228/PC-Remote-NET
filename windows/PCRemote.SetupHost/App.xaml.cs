using System.Globalization;

namespace PCRemote.SetupHost;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        SetupLocalization.ApplyCulture();
        base.OnStartup(e);
    }
}
