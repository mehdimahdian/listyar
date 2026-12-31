namespace ListYar.Core;

public sealed record Issue(bool IsError, string Subject, string Message);

public static class Validation
{
    public static bool IsNationalCode(string? code)
    {
        if (code is not { Length: 10 } || !code.All(char.IsAsciiDigit) || code.Distinct().Count() == 1) return false;
        var r = Enumerable.Range(0, 9).Sum(i => (code[i] - '0') * (10 - i)) % 11;
        return code[9] - '0' == (r < 2 ? r : 11 - r);
    }

    public static List<Issue> Check(Workshop w, MonthlyList list, IReadOnlyList<ListEntry> entries, ExportOptions o, long minDailyWage = 0)
    {
        var issues = new List<Issue>();
        void Error(string s, string m) => issues.Add(new(true, s, m));
        void Warn(string s, string m) => issues.Add(new(false, s, m));
        var kar = TaminFiles.WorkshopLayout(o.Widths).ToDictionary(f => f.Name, f => f.Length);
        var wor = TaminFiles.WorkersLayout(o.Widths).ToDictionary(f => f.Name, f => f.Length);

        void Text(string subject, string label, string value, int width)
        {
            if (PersianText.HasForbidden(value)) Error(subject, $"«{label}» نباید شامل نویسه‌های \" ' < > & باشد.");
            var size = TaminFiles.EncodeText(value, o.Text).Length;
            if (size > width) Error(subject, $"«{label}» برای این قالب بلند است ({size} از {width}).");
        }
        void Code(string subject, string label, string value, int width)
        {
            if (value.Length > width) Error(subject, $"«{label}» برای این قالب بلند است ({value.Length} از {width}).");
            else if (value.Any(c => !char.IsAscii(c))) Error(subject, $"«{label}» فقط باید رقم یا نویسهٔ لاتین باشد.");
        }

        const string W = "کارگاه";
        if (w.Code.Length != 10 || !w.Code.All(char.IsAsciiDigit)) Error(W, "کد کارگاه باید ۱۰ رقم باشد.");
        if (string.IsNullOrWhiteSpace(w.Name)) Error(W, "نام کارگاه وارد نشده است.");
        if (string.IsNullOrWhiteSpace(w.Employer)) Error(W, "نام کارفرما وارد نشده است.");
        Text(W, "نام کارگاه", w.Name, kar["DSK_NAME"]); Text(W, "نام کارفرما", w.Employer, kar["DSK_FARM"]);
        Text(W, "نشانی", w.Address, kar["DSK_ADRS"]); Text(W, "شرح لیست", list.Description, kar["DSK_DISC"]);
        Code(W, "شماره لیست", list.ListNo, kar["DSK_LISTNO"]); Code(W, "ردیف پیمان", w.ContractRow, kar["MON_PYM"]);
        if (entries.Count == 0) Error(W, "لیست هیچ بیمه‌شده‌ای ندارد.");

        var monthDays = Jalali.DaysInMonth(list.Year, list.Month);
        string monthStart = $"{list.Year:0000}{list.Month:00}01", monthEnd = $"{list.Year:0000}{list.Month:00}{monthDays:00}";
        foreach (var e in entries)
        {
            var p = e.Person;
            var who = p.FullName is { Length: > 0 } n ? $"{e.Row}. {n}" : $"ردیف {e.Row}";
            if (p.FirstName == "" || p.LastName == "") Error(who, "نام یا نام خانوادگی وارد نشده است.");
            Text(who, "نام", p.FirstName, wor["DSW_FNAME"]); Text(who, "نام خانوادگی", p.LastName, wor["DSW_LNAME"]);
            Text(who, "نام پدر", p.FatherName, wor["DSW_DNAME"]); Text(who, "محل صدور", p.IssuePlace, wor["DSW_IDPLC"]);
            Text(who, "شرح شغل", e.JobTitle, wor["DSW_OCP"]); Text(who, "ملیت", p.Nationality, wor["DSW_NAT"]);
            Code(who, "شماره شناسنامه", p.IdNumber, wor["DSW_IDNO"]); Code(who, "کد شغل", e.JobCode, wor["DSW_JOB"]);

            if (p.InsuranceNo == "" || !p.InsuranceNo.All(char.IsAsciiDigit)) Error(who, "شماره بیمه وارد نشده یا عددی نیست.");
            else if (p.InsuranceNo.Length > wor["DSW_ID1"])
                Error(who, $"شماره بیمه {p.InsuranceNo.Length} رقمی در این قالب جا نمی‌شود؛ در تنظیمات، طول فیلدهای «سند ۱۳۹۲» را انتخاب کنید.");
            if (p.NationalCode == "") { if (!p.IsForeign) Error(who, "کد ملی وارد نشده است."); }
            else if (!IsNationalCode(p.NationalCode))
            {
                if (!p.IsForeign) Error(who, "کد ملی معتبر نیست.");
                else Code(who, "کد ملی", p.NationalCode, wor["PER_NATCOD"]);
            }
            if (e.JobCode == "") Warn(who, "کد شغل وارد نشده است.");
            else if (e.IsHardJob && w.HardJobRate == 0) Warn(who, "کد شغل سخت و زیان‌آور است اما نرخ ۴٪ برای کارگاه تعیین نشده است.");

            if (e.Days < 0 || e.Days > monthDays) Error(who, $"روزهای کارکرد باید بین ۰ و {monthDays} باشد.");
            if (e.DailyWage < 0 || e.MonthlyWage < 0 || e.Benefits < 0 || e.IrregularBenefits < 0 || e.NonInsurable < 0) Error(who, "مبلغ منفی مجاز نیست.");
            if (e.Days > 0 && e.DailyWage == 0) Error(who, "دستمزد روزانه وارد نشده است.");
            if (e.Days == 0 && e.Insurable > 0) Warn(who, "کارکرد صفر است اما مبلغ مشمول دارد.");
            if (e.MonthlyWageOverride is not null) Warn(who, "دستمزد ماهانه با «روز × دستمزد روزانه» برابر نیست.");
            if (minDailyWage > 0 && e.DailyWage > 0 && e.DailyWage < minDailyWage) Warn(who, "دستمزد روزانه کمتر از حداقل تعیین‌شده در تنظیمات است.");

            foreach (var (label, value) in new[] { ("تاریخ تولد", p.BirthDate), ("تاریخ صدور", p.IssueDate), ("تاریخ شروع به کار", e.StartDate), ("تاریخ ترک کار", e.EndDate) })
                if (value != "" && Jalali.Parse(value) != value) Error(who, $"«{label}» تاریخ درستی نیست.");
            if (p.BirthDate == "") Warn(who, "تاریخ تولد وارد نشده است.");
            if (e.StartDate != "" && string.CompareOrdinal(e.StartDate, monthEnd) > 0) Error(who, "تاریخ شروع به کار بعد از پایان این ماه است.");
            if (e.EndDate != "" && string.CompareOrdinal(e.EndDate, monthStart) < 0 && e.Days > 0) Error(who, "تاریخ ترک کار پیش از این ماه است اما کارکرد دارد.");
            else
            {
                // Days worked can't exceed the part of the month between starting and leaving.
                var from = e.StartDate.Length == 8 && string.CompareOrdinal(e.StartDate, monthStart) > 0 && string.CompareOrdinal(e.StartDate, monthEnd) <= 0 ? int.Parse(e.StartDate[6..]) : 1;
                var to = e.EndDate.Length == 8 && string.CompareOrdinal(e.EndDate, monthStart) >= 0 && string.CompareOrdinal(e.EndDate, monthEnd) < 0 ? int.Parse(e.EndDate[6..]) : monthDays;
                if (to >= from && e.Days > to - from + 1) Warn(who, $"با توجه به تاریخ شروع یا ترک کار، کارکرد نباید بیشتر از {to - from + 1} روز باشد.");
            }
            if (e.StartDate != "" && e.EndDate != "" && string.CompareOrdinal(e.StartDate, e.EndDate) > 0) Error(who, "تاریخ ترک کار پیش از شروع به کار است.");
        }
        foreach (var (label, key) in new (string, Func<ListEntry, string>)[] { ("شماره بیمه", e => e.Person.InsuranceNo), ("کد ملی", e => e.Person.NationalCode) })
            foreach (var g in entries.Where(e => key(e) != "").GroupBy(key).Where(g => g.Count() > 1))
                Error(string.Join("، ", g.Select(e => e.Person.FullName)), $"{label} {g.Key} تکراری است.");

        var t = ListTotals.Of(w, list, entries);
        if (t.Total > 999_999_999_999) Error(W, "جمع مبالغ از ۱۲ رقم بیشتر است و در فایل جا نمی‌شود.");
        if (w.EmployerRate + w.UnemploymentRate != Math.Truncate(w.EmployerRate + w.UnemploymentRate))
            Error(W, "جمع نرخ کارفرما و بیمه بیکاری باید عدد صحیح باشد.");
        return issues;
    }
}
