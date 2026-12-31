using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ListYar.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ListYar.App;

/// <summary>Preview, print, PDF and Excel for one or more related reports.</summary>
public static class ReportWindow
{
    public static List<(string Name, Func<Report> Make)> ForList(Workshop w, MonthlyList l, IReadOnlyList<ListEntry> e)
    {
        var before = App.Db.Lists(w.Id).FirstOrDefault(p => p.ListNo == l.ListNo && (p.Year, p.Month) == (l.Month == 1 ? (l.Year - 1, 12) : (l.Year, l.Month - 1)));
        return
        [
            ("لیست ماهانه", () => Reports.Monthly(w, l, e)), ("خلاصه وضعیت", () => Reports.Summary(w, l, e)), ("ورود و خروج", () => Reports.Movements(w, l, e, before is null ? [] : App.Db.Entries(w, before))),
            ("مشخصات افراد", () => Reports.People($"{w.Name} - {l.Display}", [.. e.Select(x => x.Person)])), ("خلاصهٔ سال", () => Reports.Year(App.Db, w, l.Year))
        ];
    }

    public static async void Show(IReadOnlyList<(string Name, Func<Report> Make)> reports, int first = 0)
    {
        var file = Path.Combine(Path.GetTempPath(), $"listyar-{Guid.NewGuid():N}.html");
        var current = reports[first].Make();
        void Write() => File.WriteAllText(file, Reports.Html(current));
        Write();

        var web = new WebView2();
        var pick = new ComboBox { ItemsSource = reports.Select(r => r.Name).ToList(), SelectedIndex = first, MinWidth = 170, Margin = new(0, 0, 10, 8), Visibility = reports.Count > 1 ? Visibility.Visible : Visibility.Collapsed };
        var body = new DockPanel { Margin = new(14, 12, 14, 12) };
        var w = Ui.Dialog("پیش‌نمایش گزارش", body, 1160);
        w.SizeToContent = SizeToContent.Manual; w.Height = Math.Min(860, SystemParameters.WorkArea.Height - 30); w.ResizeMode = ResizeMode.CanResize;
        var ready = false;

        void Print() { if (ready) web.CoreWebView2.ShowPrintUI(CoreWebView2PrintDialogKind.System); }
        string? Ask(string filter, string ext)
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = current.Title + ext };
            return d.ShowDialog(w) == true ? d.FileName : null;
        }
        async void Pdf()
        {
            if (!ready || Ask("PDF|*.pdf", ".pdf") is not { } f) return;
            var s = web.CoreWebView2.Environment.CreatePrintSettings();
            s.Orientation = current.Landscape ? CoreWebView2PrintOrientation.Landscape : CoreWebView2PrintOrientation.Portrait;
            (s.PageWidth, s.PageHeight) = (8.27, 11.69); s.ShouldPrintBackgrounds = true; s.ShouldPrintHeaderAndFooter = false;
            try { if (!await web.CoreWebView2.PrintToPdfAsync(f, s)) Ui.Error("PDF ساخته نشد", "شاید همین فایل در برنامهٔ دیگری باز باشد."); else w.Title = "PDF ذخیره شد: " + f; }
            catch (Exception x) when (x is System.Runtime.InteropServices.COMException or ArgumentException) { Ui.Error("PDF ساخته نشد", x.Message); }
        }
        void Xls() { if (Ask("Excel|*.xlsx", ".xlsx") is { } f) { Excel.Export(f, current); w.Title = "اکسل ذخیره شد: " + f; } }

        var bar = Ui.Wrap(pick, Ui.Button("چاپ", Print, "\uE749", "Ctrl+P", true), Ui.Button("ذخیرهٔ PDF", Pdf, "\uE74E", "Ctrl+S"), Ui.Button("اکسل", Xls, "\uE9F9", "Ctrl+E"), Ui.Button("بستن", () => w.Close(), null, "Esc"));
        DockPanel.SetDock(bar, Dock.Top); body.Children.Add(bar); body.Children.Add(web);
        pick.SelectionChanged += (_, _) => { current = reports[pick.SelectedIndex].Make(); Write(); if (ready) web.CoreWebView2.Reload(); };
        w.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            Action? run = e.Key switch { Key.P => Print, Key.S => Pdf, Key.E => Xls, _ => null };
            if (run is not null) { e.Handled = true; run(); }
        };
        // The page holds personal data, so it does not outlive the window.
        w.Closed += (_, _) => { web.Dispose(); try { File.Delete(file); } catch (IOException) { } };
        w.Loaded += async (_, _) =>
        {
            try
            {
                await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(App.DataFolder, "WebView")));
                web.CoreWebView2.Settings.IsScriptEnabled = false; web.CoreWebView2.Settings.AreDevToolsEnabled = false; web.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;
                web.CoreWebView2.Navigate(new Uri(file).AbsoluteUri);
                ready = true;
            }
            catch (WebView2RuntimeNotFoundException)
            {
                body.Children.Remove(web);
                body.Children.Add(Ui.Text("پیش‌نمایش به «Microsoft Edge WebView2» نیاز دارد که روی این ویندوز نیست. خروجی اکسل کار می‌کند؛ برای چاپ و PDF آن را از سایت مایکروسافت نصب کنید.", "H2"));
            }
        };
        w.ShowDialog();
        await Task.CompletedTask;
    }
}
