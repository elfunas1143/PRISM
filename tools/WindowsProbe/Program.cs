using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1)
            return 2;

        Application.EnableVisualStyles();
        using var form = new Form { Text = "Project Launcher · Windows / WebView2", Width = 720, Height = 420 };
        using var view = new WebView2 { Dock = DockStyle.Fill };
        using var timeout = new System.Windows.Forms.Timer { Interval = 25000 };
        int result = 1;
        form.Controls.Add(view);
        timeout.Tick += (_, _) =>
        {
            Console.Error.WriteLine("WebView2 probe timed out.");
            form.Close();
        };

        form.Shown += async (_, _) =>
        {
            try
            {
                nint window = form.Handle;
                if (!IsWindowVisible(window))
                    throw new InvalidOperationException("The probe window is invisible.");
                ShowWindow(window, 0);
                try
                {
                    if (IsWindowVisible(window))
                        throw new InvalidOperationException("The probe window did not hide.");
                }
                finally
                {
                    ShowWindow(window, 5);
                }

                if (!IsWindowVisible(window))
                    throw new InvalidOperationException("The probe window did not restore.");
                Console.WriteLine("PROJECT_LAUNCHER_WINDOWS_OK");

                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: args[0]);
                await view.EnsureCoreWebView2Async(environment);
                view.NavigationCompleted += async (_, navigation) =>
                {
                    try
                    {
                        if (!navigation.IsSuccess)
                            throw new InvalidOperationException(navigation.WebErrorStatus.ToString());
                        string value = await view.ExecuteScriptAsync("document.querySelector('main').textContent");
                        if (value != "\"Launcher WebView2\"")
                            throw new InvalidOperationException("Unexpected DOM result.");
                        Console.WriteLine($"PROJECT_LAUNCHER_WEBVIEW_OK {environment.BrowserVersionString}");
                        result = 0;
                    }
                    catch (Exception error) { Console.Error.WriteLine(error.Message); }
                    finally { form.Close(); }
                };
                view.NavigateToString("<!doctype html><html lang='en'><title>Launcher</title><main>Launcher WebView2</main></html>");
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                form.Close();
            }
        };

        timeout.Start();
        Application.Run(form);
        return result;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);
}
