namespace BreatheHoursChecker;

static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        var userBrowsersPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BreatheHoursChecker",
            "pw-browsers");
        var bundledBrowsersPath = Path.Combine(AppContext.BaseDirectory, "pw-browsers");

        // Prefer a runtime-installed, per-user browser when present. Otherwise use
        // the browser shipped beside a published copy of the application.
        var browsersPath = Directory.Exists(userBrowsersPath)
            ? userBrowsersPath
            : Directory.Exists(bundledBrowsersPath)
                ? bundledBrowsersPath
                : userBrowsersPath;

        Environment.SetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH", browsersPath);

        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();
        Application.Run(new Form1());
    }    
}
