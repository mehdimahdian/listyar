using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ListYar.Core;
using Validation = ListYar.Core.Validation;

namespace ListYar.App;

/// <summary>The forms for workshops, people and lists.</summary>
public static class Forms
{
    private static string? Digits(string v, params int[] lengths) =>
        !v.All(char.IsAsciiDigit) || !lengths.Contains(v.Length) ? $"باید {string.Join(" یا ", lengths.Select(l => Reports.Fa(l)))} رقم باشد." : null;
    private static string Rate(decimal d) => d.ToString("0.##", CultureInfo.InvariantCulture);
    private static decimal Rate(string s) => decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0;

    /// <summary>One screen that sets up a workshop, and for a new one also its first list. Returns that list when made.</summary>
    public static (Workshop? Workshop, MonthlyList? FirstList) Workshop(Workshop? existing, Workshop? template = null)
    {
        var w = existing ?? new Workshop();
        if (existing is null && template is not null)
            (w.Employer, w.Address, w.WorkerRate, w.EmployerRate, w.UnemploymentRate, w.HardJobRate) =
                (template.Employer, template.Address, template.WorkerRate, template.EmployerRate, template.UnemploymentRate, template.HardJobRate);
        var others = App.Db.Workshops();
        var (year, month) = Jalali.CurrentMonth;
        string makeList = "1", copyFrom = Nobody;
        var sources = new Dictionary<string, Workshop>();
        foreach (var o in others.Where(o => App.Db.Lists(o.Id).Count > 0)) sources[o.Display] = o;

        var fields = new List<Field>
        {
            new("کد کارگاه", FieldKind.Text, () => w.Code, v => w.Code = v) { Required = true, Hint = "ده رقم، همان کدی که شعبه داده است.", Check = v => Digits(v, 10) },
            new("ردیف پیمان", FieldKind.Text, () => w.ContractRow, v => w.ContractRow = v == "" ? "000" : v.PadLeft(3, '0')) { Hint = "اگر پیمان ندارید ۰۰۰ بماند.", Check = v => v.Length > 3 || !v.All(char.IsAsciiDigit) ? "حداکثر سه رقم." : null },
            new("نام کارگاه", FieldKind.Text, () => w.Name, v => w.Name = v) { Required = true },
            new("نام کارفرما", FieldKind.Text, () => w.Employer, v => w.Employer = v) { Required = true },
            new("نشانی", FieldKind.Text, () => w.Address, v => w.Address = v) { Wide = true },
            new("نرخ سهم بیمه‌شده (٪)", FieldKind.Number, () => Rate(w.WorkerRate), v => w.WorkerRate = Rate(v)),
            new("نرخ سهم کارفرما (٪)", FieldKind.Number, () => Rate(w.EmployerRate), v => w.EmployerRate = Rate(v)),
            new("نرخ بیمه بیکاری (٪)", FieldKind.Number, () => Rate(w.UnemploymentRate), v => w.UnemploymentRate = Rate(v)),
            new("نرخ مشاغل سخت و زیان‌آور (٪)", FieldKind.Number, () => Rate(w.HardJobRate), v => w.HardJobRate = Rate(v)) { Hint = "معمولاً ۰؛ برای کارگاه سخت و زیان‌آور ۴." }
        };
        if (existing is null)
        {
            fields.Add(new($"لیست {Jalali.MonthNames[month - 1]} {Reports.Fa(year.ToString())} را هم همین حالا بساز", FieldKind.Flag, () => makeList, v => makeList = v) { Wide = true });
            if (sources.Count > 0)
                fields.Add(new("آوردن نفرات و دستمزدها از آخرین لیستِ", FieldKind.Choice, () => copyFrom, v => copyFrom = v) { Options = [Nobody, .. sources.Keys], Wide = true });
        }
        MonthlyList? first = null;
        var saved = Form.Show(existing is null ? "کارگاه جدید" : "ویرایش کارگاه", "فقط موارد ستاره‌دار لازم است. با Enter به خانهٔ بعد بروید.", fields, finish: () =>
        {
            if (others.Any(o => o.Id != w.Id && o.Code == w.Code && o.ContractRow == w.ContractRow)) return "کارگاهی با همین کد و ردیف پیمان قبلاً ثبت شده است.";
            App.Db.InTransaction(() =>
            {
                App.Db.Save(w);
                if (existing is not null || makeList != "1") return;
                first = sources.TryGetValue(copyFrom, out var from)
                    ? App.Db.CopyList(w, App.Db.Lists(from.Id)[0], year, month, "01")
                    : new MonthlyList { WorkshopId = w.Id, Year = year, Month = month, Description = TaminFiles.Descriptions[0] };
                if (first.Id == 0) App.Db.Save(first);
            });
            return null;
        });
        return saved ? (w, first) : (null, null);
    }
    private const string Nobody = "هیچ‌کدام (لیست خالی)";

    public static Person? Person(Person? existing, string typed = "")
    {
        // Edit a copy, so cancelling leaves the original untouched.
        var p = existing?.Clone() ?? new Person();
        if (existing is null && PersianText.Normalize(typed) is { Length: > 0 } t)
        {
            if (t.All(char.IsAsciiDigit)) { if (t.Length == 10 && Validation.IsNationalCode(t)) p.NationalCode = t; else p.InsuranceNo = t; }
            else if (t.Split(' ', 2) is [var a, var b]) (p.FirstName, p.LastName) = (a, b); else p.LastName = t;
        }
        var others = App.Db.People().Where(o => o.Id != p.Id).ToList();
        var ok = Form.Show(existing is null ? "بیمه‌شدهٔ جدید" : "ویرایش بیمه‌شده", "مشخصات را دقیقاً مطابق شناسنامه و دفترچهٔ بیمه بنویسید.",
        [
            new("نام", FieldKind.Text, () => p.FirstName, v => p.FirstName = v) { Required = true },
            new("نام خانوادگی", FieldKind.Text, () => p.LastName, v => p.LastName = v) { Required = true },
            new("شماره بیمه", FieldKind.Text, () => p.InsuranceNo, v => p.InsuranceNo = v) { Required = true, Check = v => Digits(v, 8, 10) },
            new("کد ملی", FieldKind.Text, () => p.NationalCode, v => p.NationalCode = v) { Hint = "برای اتباع خارجی لازم نیست.", Check = v => v.All(char.IsAsciiDigit) && v.Length == 10 ? null : "باید ده رقم باشد." },
            new("نام پدر", FieldKind.Text, () => p.FatherName, v => p.FatherName = v),
            new("شماره شناسنامه", FieldKind.Text, () => p.IdNumber, v => p.IdNumber = v),
            new("محل صدور", FieldKind.Text, () => p.IssuePlace, v => p.IssuePlace = v),
            new("تاریخ صدور", FieldKind.Date, () => p.IssueDate, v => p.IssueDate = v),
            new("تاریخ تولد", FieldKind.Date, () => p.BirthDate, v => p.BirthDate = v) { Hint = "مثل ۱۳۶۵/۰۱/۳۱" },
            new("جنسیت", FieldKind.Choice, () => p.Gender, v => p.IsFemale = v == "زن") { Options = ["مرد", "زن"] },
            new("ملیت", FieldKind.Choice, () => p.Nationality, v => p.Nationality = v == "" ? Core.Person.Iranian : v) { Options = [Core.Person.Iranian, Core.Person.Foreign], FreeText = true },
            new("کد شغل", FieldKind.Job, () => p.JobCode, v => p.JobCode = v) { Check = v => v.Length > 6 ? "حداکثر شش نویسه." : null },
            new("شرح شغل", FieldKind.Text, () => p.JobTitle, v => p.JobTitle = v) { Wide = true }
        ], finish: () =>
        {
            if (p is { NationalCode: not "", IsForeign: false } && !Validation.IsNationalCode(p.NationalCode)) return "کد ملی درست نیست؛ رقم‌ها را دوباره بررسی کنید.";
            if (others.FirstOrDefault(o => o.InsuranceNo == p.InsuranceNo) is { } a) return $"این شماره بیمه قبلاً برای «{a.FullName}» ثبت شده است.";
            if (p.NationalCode != "" && others.FirstOrDefault(o => o.NationalCode == p.NationalCode) is { } b) return $"این کد ملی قبلاً برای «{b.FullName}» ثبت شده است.";
            App.Db.Save(p);
            return null;
        });
        return ok ? p : null;
    }

    public static bool Extra(Person p)
    {
        var x = App.Db.Extra(p.Id);
        var image = new Image { Height = 130, Margin = new(0, 6, 0, 6), HorizontalAlignment = HorizontalAlignment.Left };
        void ShowPhoto() => image.Source = x.Photo is null ? null : Picture(x.Photo);
        ShowPhoto();
        var photo = Ui.Stack(Ui.Text("عکس", "H2"), image, Ui.Wrap(
            Ui.Button("انتخاب عکس", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = "عکس|*.jpg;*.jpeg;*.png;*.bmp" };
                if (d.ShowDialog() != true) return;
                if (new FileInfo(d.FileName).Length > 2_000_000) { Ui.Error("عکس بزرگ است", "عکس باید کوچک‌تر از ۲ مگابایت باشد."); return; }
                var b = File.ReadAllBytes(d.FileName);
                if (Picture(b) is null) { Ui.Error("عکس باز نشد", "این فایل، عکس سالمی نیست."); return; }
                x.Photo = b; ShowPhoto();
            }, "\uE8B9"),
            Ui.Button("حذف عکس", () => { x.Photo = null; ShowPhoto(); }, "\uE74D")));
        return Form.Show("اطلاعات تکمیلی", $"{p.FirstName} {p.LastName} - همهٔ موارد اختیاری است و در فایل XML تکمیلی نوشته می‌شود.",
            [.. PersonExtra.Fields.Select(f => new Field(f.Label, FieldKind.Text, () => (string)f.Property.GetValue(x)!, v => f.Property.SetValue(x, v)) { Wide = f.Label.EndsWith("نشانی") || f.Label.StartsWith("نشانی محل") })],
            finish: () => { App.Db.SaveExtra(x); return null; }, extra: photo);
    }

    private static BitmapImage? Picture(byte[] b)
    {
        try
        {
            var i = new BitmapImage();
            i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = new MemoryStream(b); i.EndInit();
            return i;
        }
        catch (Exception x) when (x is NotSupportedException or FileFormatException or ArgumentException) { return null; }
    }

    public static bool Wage(Person p)
    {
        var (year, month) = Jalali.CurrentMonth;
        var last = App.Db.Wages(p.Id).FirstOrDefault();
        var r = new WageRecord { PersonId = p.Id, Year = year, Month = month, DailyWage = last?.DailyWage ?? 0, Benefits = last?.Benefits ?? 0 };
        var history = App.Db.Wages(p.Id);
        var past = history.Count == 0 ? null : Ui.Card([Ui.Text("سابقه", "H2"),
            .. history.Take(12).Select(h => Ui.Text(Reports.Fa($"از {Jalali.MonthNames[h.Month - 1]} {h.Year}: ") + $"روزانه {Reports.Fa(h.DailyWage)}، مزایا {Reports.Fa(h.Benefits)} ریال"))]);
        return Form.Show("دستمزد و مزایای مستمر", $"{p.FirstName} {p.LastName} - از ماهی که می‌نویسید به بعد، در لیست‌های تازه به‌طور خودکار استفاده می‌شود.",
        [
            new("از سال", FieldKind.Number, () => r.Year.ToString(), v => r.Year = int.Parse(v)) { Required = true, Check = Year },
            new("از ماه", FieldKind.Choice, () => Jalali.MonthNames[r.Month - 1], v => r.Month = Array.IndexOf(Jalali.MonthNames, v) + 1) { Options = Jalali.MonthNames, Required = true },
            new("دستمزد روزانه (ریال)", FieldKind.Number, () => r.DailyWage.ToString(), v => r.DailyWage = long.Parse(v)) { Required = true, Check = Whole },
            new("مزایای مستمر ماهانه (ریال)", FieldKind.Number, () => r.Benefits.ToString(), v => r.Benefits = v == "" ? 0 : long.Parse(v)) { Check = Whole }
        ], finish: () => { App.Db.SaveWage(r); return null; }, extra: past);
    }
    private static string? Whole(string v) => long.TryParse(v, out var n) && n <= 99_999_999_999 ? null : "یک عدد صحیح بنویسید.";
    private static string? Year(string v) => int.TryParse(v, out var y) && y is >= 1300 and <= 1499 ? null : "سال را چهاررقمی بنویسید، مثل ۱۴۰۵.";

    public static MonthlyList? List(Workshop w, MonthlyList? existing)
    {
        var (year, month) = Jalali.CurrentMonth;
        var l = existing ?? new MonthlyList { WorkshopId = w.Id, Year = year, Month = month, ListNo = App.Db.NextListNo(w.Id, year, month), Description = TaminFiles.Descriptions[0] };
        var number = l.ListNo;
        var ok = Form.Show(existing is null ? "لیست ماهانهٔ جدید" : "مشخصات لیست", existing is null ? "یک لیست خالی می‌سازد. برای ادامهٔ ماه قبل، به‌جای این فرم Ctrl+D بزنید." : w.Display,
        [
            new("سال", FieldKind.Number, () => l.Year.ToString(), v => year = int.Parse(v)) { Required = true, Check = Year },
            new("ماه", FieldKind.Choice, () => Jalali.MonthNames[l.Month - 1], v => month = Array.IndexOf(Jalali.MonthNames, v) + 1) { Options = Jalali.MonthNames, Required = true },
            new("شماره لیست", FieldKind.Text, () => l.ListNo, v => number = v.PadLeft(2, '0')) { Required = true, Check = v => v.Length > 12 || !v.All(char.IsAsciiDigit) ? "فقط رقم بنویسید." : null },
            new("شرح لیست", FieldKind.Choice, () => l.Description, v => l.Description = v) { Options = TaminFiles.Descriptions, FreeText = true },
            new("این لیست مشمول بیمه بیکاری نیست", FieldKind.Flag, () => l.NoUnemployment ? "1" : "0", v => l.NoUnemployment = v == "1") { Wide = true }
        ], finish: () =>
        {
            if (App.Db.Lists(w.Id).Any(o => o.Id != l.Id && (o.Year, o.Month, o.ListNo) == (year, month, number))) return "برای این ماه، لیستی با همین شماره هست.";
            (l.Year, l.Month, l.ListNo) = (year, month, number);
            App.Db.Save(l);
            return null;
        });
        return ok ? l : null;
    }

    public static (decimal Percent, long Fixed)? Raise()
    {
        decimal percent = 0; long add = 0;
        return Form.Show("افزایش دستمزد همه", "دستمزد روزانهٔ همهٔ افراد این لیست تغییر می‌کند. با Ctrl+Z برمی‌گردد.",
        [
            new("درصد افزایش", FieldKind.Number, () => "", v => percent = v == "" ? 0 : Rate(v)) { Hint = "مثلاً ۲۰" },
            new("مبلغ ثابت روزانه (ریال)", FieldKind.Number, () => "", v => add = v == "" ? 0 : long.Parse(v)) { Hint = "بعد از درصد اضافه می‌شود.", Check = Whole }
        ], "اعمال", () => percent == 0 && add == 0 ? "درصد یا مبلغ را بنویسید." : null) ? (percent, add) : null;
    }
}
