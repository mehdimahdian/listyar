using System.Globalization;
using System.Net;
using System.Text;

namespace ListYar.Core;

/// <summary>A report's content, independent of whether it ends up on paper, as PDF or in Excel. Numeric cells are long or int.</summary>
public sealed record Report(string Title, List<(string Label, string Value)> Header, List<string> Columns, List<object?[]> Rows,
    object?[]? Totals, List<(string Label, string Value)> Footer, string[] Signatures, bool Landscape = true);

public static class Reports
{
    public static string Fa(object? v)
    {
        var s = v switch { null => "", long or int => Convert.ToInt64(v).ToString("#,##0", CultureInfo.InvariantCulture).Replace(',', '٬'), _ => v.ToString()! };
        return string.Concat(s.Select(c => char.IsAsciiDigit(c) ? (char)('۰' + c - '0') : c));
    }
    private static string Rial(long v) => v.ToString("#,##0", CultureInfo.InvariantCulture).Replace(',', '٬') + " ریال";

    private static List<(string, string)> Head(Workshop w, MonthlyList l) =>
    [
        ("نام کارگاه", w.Name), ("کد کارگاه", w.Code), ("نام کارفرما", w.Employer), ("ردیف پیمان", w.ContractRow),
        ("ماه و سال", $"{l.MonthName} {l.Year}"), ("شماره لیست", l.ListNo), ("شرح لیست", l.Description), ("نشانی", w.Address)
    ];

    public static Report Monthly(Workshop w, MonthlyList l, IReadOnlyList<ListEntry> e)
    {
        var t = ListTotals.Of(w, l, e);
        return new($"صورت دستمزد، حقوق و مزایای {l.MonthName} {l.Year}", Head(w, l),
            ["ردیف", "شماره بیمه", "نام و نام خانوادگی", "نام پدر", "کد ملی", "ش.ش", "شغل", "شروع به کار", "ترک کار", "روز", "دستمزد روزانه",
                "دستمزد ماهانه", "مزایای مشمول", "جمع مشمول", "جمع کل", "سهم بیمه‌شده"],
            [.. e.Select((x, i) => new object?[] { i + 1, x.Person.InsuranceNo, $"{x.Person.FirstName} {x.Person.LastName}", x.Person.FatherName, x.Person.NationalCode,
                x.Person.IdNumber, x.JobTitle, x.StartText, x.EndText, x.Days, x.DailyWage, x.MonthlyWage, x.AllBenefits, x.Insurable, x.Total, x.WorkerPremium })],
            ["", "", $"جمع {t.People} نفر", "", "", "", "", "", "", t.Days, t.DailyWage, t.MonthlyWage, t.Benefits, t.Insurable, t.Total, t.WorkerPremium],
            [.. Premiums(w, l, t)], ["تهیه‌کننده", "مهر و امضای کارفرما", "دریافت‌کننده (شعبه)"]);
    }

    private static IEnumerable<(string, string)> Premiums(Workshop w, MonthlyList l, ListTotals t)
    {
        static string R(decimal r) => r.ToString("0.##", CultureInfo.InvariantCulture) + "٪";
        yield return ($"سهم بیمه‌شده ({R(w.WorkerRate)})", Rial(t.WorkerPremium));
        yield return ($"سهم کارفرما ({R(w.EmployerRate)})", Rial(t.EmployerPremium));
        yield return (l.NoUnemployment ? "بیمه بیکاری (غیرمشمول)" : $"بیمه بیکاری ({R(w.UnemploymentRate)})", Rial(t.UnemploymentPremium));
        if (t.HardJobPremium > 0) yield return ($"مشاغل سخت و زیان‌آور ({R(w.HardJobRate)})", Rial(t.HardJobPremium));
        yield return ("جمع قابل پرداخت", Rial(t.Payable));
        yield return ("به حروف", Words(t.Payable) + " ریال");
    }

    /// <summary>The covering form ListDisk's help asks employers to hand in with a list.</summary>
    public static Report Summary(Workshop w, MonthlyList l, IReadOnlyList<ListEntry> e)
    {
        var t = ListTotals.Of(w, l, e);
        return new($"خلاصه وضعیت صورت دستمزد {l.MonthName} {l.Year}", Head(w, l), ["شرح", "مقدار"],
            [
                ["تعداد بیمه‌شدگان مرد (نفر)", t.Men], ["تعداد بیمه‌شدگان زن (نفر)", t.Women], ["جمع بیمه‌شدگان (نفر)", t.People],
                ["جمع روزهای کارکرد", t.Days], ["جمع دستمزد ماهانه (ریال)", t.MonthlyWage], ["جمع مزایای ماهانه مشمول (ریال)", t.Benefits],
                ["جمع دستمزد و مزایای مشمول (ریال)", t.Insurable], ["جمع دستمزد و مزایای مشمول و غیرمشمول (ریال)", t.Total],
                ["حق بیمه سهم بیمه‌شدگان (ریال)", t.WorkerPremium], ["حق بیمه سهم کارفرما (ریال)", t.EmployerPremium],
                ["بیمه بیکاری (ریال)", t.UnemploymentPremium], ["حق بیمه مشاغل سخت و زیان‌آور (ریال)", t.HardJobPremium]
            ],
            ["جمع کل حق بیمه (ریال)", t.Payable], [("به حروف", Words(t.Payable) + " ریال")],
            ["مهر و امضای کارفرما یا نمایندهٔ قانونی", "نام و امضای متصدی دریافت و مهر شعبه"], false);
    }

    public static Report Movements(Workshop w, MonthlyList l, IReadOnlyList<ListEntry> now, IReadOnlyList<ListEntry> before)
    {
        var old = before.Select(e => e.PersonId).ToHashSet();
        var current = now.Select(e => e.PersonId).ToHashSet();
        object?[] Row(string kind, ListEntry e) => [kind, e.Person.InsuranceNo, $"{e.Person.FirstName} {e.Person.LastName}", e.Person.NationalCode, e.JobTitle, e.StartText, e.EndText];
        List<object?[]> rows = [.. now.Where(e => e.StartDate != "" || (before.Count > 0 && !old.Contains(e.PersonId))).Select(e => Row("ورود", e)),
            .. now.Where(e => e.EndDate != "").Select(e => Row("ترک کار", e)), .. before.Where(e => e.EndDate == "" && !current.Contains(e.PersonId)).Select(e => Row("حذف‌شده از لیست", e))];
        return new($"ورود و خروج کارکنان در {l.MonthName} {l.Year}", Head(w, l), ["وضعیت", "شماره بیمه", "نام و نام خانوادگی", "کد ملی", "شغل", "شروع به کار", "ترک کار"],
            rows, null, [("تعداد", rows.Count.ToString())], ["مهر و امضای کارفرما"], false);
    }

    public static Report People(string scope, IReadOnlyList<Person> people) =>
        new("مشخصات بیمه‌شدگان", [("محدوده", scope), ("تعداد", people.Count.ToString())],
            ["ردیف", "شماره بیمه", "نام خانوادگی", "نام", "نام پدر", "کد ملی", "ش.ش", "محل صدور", "تاریخ تولد", "جنسیت", "ملیت", "کد شغل", "شغل"],
            [.. people.Select((p, i) => new object?[] { i + 1, p.InsuranceNo, p.LastName, p.FirstName, p.FatherName, p.NationalCode, p.IdNumber, p.IssuePlace, Jalali.Display(p.BirthDate), p.Gender, p.Nationality, p.JobCode, p.JobTitle })],
            null, [], []);

    public static Report History(Store s, Person p)
    {
        var workshops = s.Workshops().ToDictionary(w => w.Id);
        var rows = s.History(p.Id).Select(e => (e, l: s.List(e.ListId)!)).OrderBy(x => x.l.Year).ThenBy(x => x.l.Month).ThenBy(x => x.l.ListNo).ToList();
        foreach (var (e, l) in rows) e.WorkerRate = workshops[l.WorkshopId].WorkerRate;
        return new("سابقهٔ کارکرد و دستمزد", [("نام و نام خانوادگی", $"{p.FirstName} {p.LastName}"), ("شماره بیمه", p.InsuranceNo), ("کد ملی", p.NationalCode), ("نام پدر", p.FatherName)],
            ["سال", "ماه", "کارگاه", "لیست", "شغل", "روز", "دستمزد روزانه", "دستمزد ماهانه", "مزایای مشمول", "جمع مشمول", "جمع کل", "سهم بیمه‌شده"],
            [.. rows.Select(x => new object?[] { x.l.Year.ToString(), x.l.MonthName, workshops[x.l.WorkshopId].Name, x.l.ListNo, x.e.JobTitle, x.e.Days, x.e.DailyWage, x.e.MonthlyWage, x.e.AllBenefits, x.e.Insurable, x.e.Total, x.e.WorkerPremium })],
            ["جمع", "", "", "", "", rows.Sum(x => x.e.Days), "", rows.Sum(x => x.e.MonthlyWage), rows.Sum(x => x.e.AllBenefits), rows.Sum(x => x.e.Insurable), rows.Sum(x => x.e.Total), rows.Sum(x => x.e.WorkerPremium)],
            [], ["مهر و امضای کارفرما"]);
    }

    public static Report Year(Store s, Workshop w, int year)
    {
        var lists = s.Lists(w.Id).Where(l => l.Year == year).OrderBy(l => l.Month).ThenBy(l => l.ListNo).Select(l => (l, t: ListTotals.Of(w, l, s.Entries(w, l)))).ToList();
        long S(Func<ListTotals, long> f) => lists.Sum(x => f(x.t));
        return new($"خلاصهٔ سال {year}", [("نام کارگاه", w.Name), ("کد کارگاه", w.Code), ("نام کارفرما", w.Employer), ("ردیف پیمان", w.ContractRow)],
            ["ماه", "لیست", "شرح", "نفرات", "روز", "جمع مشمول", "جمع کل", "سهم بیمه‌شده", "سهم کارفرما", "بیمه بیکاری", "سخت و زیان‌آور", "قابل پرداخت"],
            [.. lists.Select(x => new object?[] { x.l.MonthName, x.l.ListNo, x.l.Description, x.t.People, x.t.Days, x.t.Insurable, x.t.Total, x.t.WorkerPremium, x.t.EmployerPremium, x.t.UnemploymentPremium, x.t.HardJobPremium, x.t.Payable })],
            ["جمع سال", "", "", "", S(t => t.Days), S(t => t.Insurable), S(t => t.Total), S(t => t.WorkerPremium), S(t => t.EmployerPremium), S(t => t.UnemploymentPremium), S(t => t.HardJobPremium), S(t => t.Payable)],
            [("به حروف", Words(S(t => t.Payable)) + " ریال")], ["مهر و امضای کارفرما"]);
    }

    /// <summary>A self-contained page: no scripts, no outside resources, sized for A4.</summary>
    public static string Html(Report r)
    {
        static string E(object? v) => WebUtility.HtmlEncode(Fa(v));
        var b = new StringBuilder($$$"""
            <!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; font-src data:">
            <title>{{{E(r.Title)}}}</title><style>
            @font-face{font-family:Vazirmatn;font-weight:100 900;src:url(data:font/woff2;base64,{{{Font.Value}}}) format("woff2")}
            @page{size:A4 {{{(r.Landscape ? "landscape" : "portrait")}}};margin:11mm 10mm 14mm;@bottom-center{content:"صفحه " counter(page,persian) " از " counter(pages,persian);font:8pt Vazirmatn,Tahoma}}
            *{box-sizing:border-box}body{font:{{{(r.Landscape ? "7.8" : "10.5")}}}pt/1.5 Vazirmatn,"Segoe UI",Tahoma,sans-serif;color:#111;background:#fff;margin:0}
            h1{font-size:15pt;text-align:center;margin:0 0 8px}
            dl{display:grid;grid-template-columns:repeat({{{(r.Landscape ? 4 : 2)}}},1fr);gap:2px 18px;margin:0 0 10px;padding:7px 11px;border:1px solid #888;border-radius:5px}
            dl div{display:flex;gap:6px}dt{color:#555;white-space:nowrap}dt:after{content:":"}dd{margin:0;font-weight:600}
            table{border-collapse:collapse;width:100%}thead{display:table-header-group}tr{break-inside:avoid}
            th,td{border:1px solid #999;padding:2px 4px;text-align:right}th{background:#e8eef4;font-weight:600;text-align:center;-webkit-print-color-adjust:exact;print-color-adjust:exact}
            td.n{text-align:left;white-space:nowrap}td.w{white-space:nowrap}tr.t td{font-weight:700;background:#f3f3f3;-webkit-print-color-adjust:exact;print-color-adjust:exact}
            .f{break-inside:avoid;margin-top:8px}.f div:last-child{grid-column:1/-1}.s{display:flex;justify-content:space-around;margin-top:10px;min-height:56px;text-align:center;break-inside:avoid}
            .e{text-align:center;padding:16px;color:#555}@media screen{body{max-width:{{{(r.Landscape ? 1120 : 800)}}}px;margin:22px auto;padding:0 18px}}
            </style></head><body><h1>{{{E(r.Title)}}}</h1>
            """);
        void Pairs(List<(string Label, string Value)> p, string css)
        {
            if (p.Count == 0) return;
            b.Append($"<dl class=\"{css}\">");
            foreach (var (k, v) in p) b.Append($"<div><dt>{E(k)}</dt><dd>{E(v)}</dd></div>");
            b.Append("</dl>");
        }
        void Row(object?[] row, string css)
        {
            b.Append($"<tr{css}>");
            foreach (var v in row) b.Append(v is long or int ? $"<td class=\"n\">{E(v)}</td>" : $"<td{(v is string { Length: < 26 } ? " class=\"w\"" : "")}>{E(v)}</td>");
            b.Append("</tr>");
        }
        Pairs(r.Header, "h");
        b.Append("<table><thead><tr>");
        foreach (var c in r.Columns) b.Append($"<th>{E(c)}</th>");
        b.Append("</tr></thead><tbody>");
        foreach (var row in r.Rows) Row(row, "");
        if (r.Rows.Count == 0) b.Append($"<tr><td class=\"e\" colspan=\"{r.Columns.Count}\">موردی برای نمایش نیست.</td></tr>");
        else if (r.Totals is not null) Row(r.Totals, " class=\"t\"");
        b.Append("</tbody></table>");
        Pairs(r.Footer, "f");
        if (r.Signatures.Length > 0) b.Append("<div class=\"s\">").AppendJoin("", r.Signatures.Select(s => $"<div>{E(s)}</div>")).Append("</div>");
        return b.Append("</body></html>").ToString();
    }

    private static readonly Lazy<string> Font = new(() =>
    {
        using var s = typeof(Reports).Assembly.GetManifestResourceStream("Vazirmatn.woff2")!;
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return Convert.ToBase64String(b);
    });

    private static readonly string[] Ones = ["", "یک", "دو", "سه", "چهار", "پنج", "شش", "هفت", "هشت", "نه", "ده", "یازده", "دوازده", "سیزده", "چهارده", "پانزده", "شانزده", "هفده", "هجده", "نوزده"];
    private static readonly string[] Tens = ["", "", "بیست", "سی", "چهل", "پنجاه", "شصت", "هفتاد", "هشتاد", "نود"];
    private static readonly string[] Hundreds = ["", "یکصد", "دویست", "سیصد", "چهارصد", "پانصد", "ششصد", "هفتصد", "هشتصد", "نهصد"];
    private static readonly string[] Scales = ["", " هزار", " میلیون", " میلیارد", " هزار میلیارد", " میلیون میلیارد", " میلیارد میلیارد"];

    public static string Words(long n)
    {
        if (n == 0) return "صفر";
        if (n < 0) return "منفی " + Words(-n);
        var groups = new List<string>();
        for (var i = 0; n > 0; i++, n /= 1000)
        {
            var g = (int)(n % 1000);
            if (g == 0) continue;
            var parts = new[] { Hundreds[g / 100], g % 100 < 20 ? Ones[g % 100] : Tens[g % 100 / 10], g % 100 < 20 ? "" : Ones[g % 10] };
            groups.Insert(0, (i == 1 && g == 1 ? "یک" : string.Join(" و ", parts.Where(p => p != ""))) + Scales[i]);
        }
        return string.Join(" و ", groups);
    }
}
