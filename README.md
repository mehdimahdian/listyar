<div align="center">

<img src="assets/icon.png" width="96" alt="">

# لیست‌یار

**لیست حق بیمهٔ تأمین اجتماعی، ساده و سریع، روی رایانهٔ خودتان**

جایگزین آزاد و امروزی برای برنامهٔ قدیمی «لیست‌دیسک» (ListDisk)

[سایت و دانلود](https://listdisk.ir) · [راهنمای کامل](docs/guide.md) · [انتقال از لیست‌دیسک](docs/migrate.md) · [لیست‌دیسک چیست؟](docs/listdisk.md) · [پرسش‌های رایج](docs/faq.md) · [برای برنامه‌نویسان](docs/development.md)

<img src="docs/images/monthly-list.png" alt="صفحهٔ لیست ماهانه با جمع حق بیمه">

</div>

<div dir="rtl">

> [!IMPORTANT]
> لیست‌یار مستقل است و به سازمان تأمین اجتماعی وابسته نیست. قالب فایل خروجی از روی سند رسمی و نسخهٔ ۲٫۷ لیست‌دیسک ساخته شده، ولی **هنوز پذیرش آن در همهٔ شعبه‌ها و در سامانهٔ فعلی تأیید نشده است**. در ماه اول، پیش از پایان مهلت، فایل را بارگذاری یا در شعبه کنترل کنید.

## دانلود

| برای چه کسی | فایل | توضیح |
|---|---|---|
| بیشتر کاربران | [ListYar-Setup.msi](https://github.com/mehdimahdian/listyar/releases/latest/download/ListYar-Setup.msi) | نصب با دو بار کلیک؛ رمز مدیر لازم ندارد |
| فلش یا رایانهٔ اداره | [ListYar-Portable.zip](https://github.com/mehdimahdian/listyar/releases/latest/download/ListYar-Portable.zip) | بدون نصب؛ اطلاعات کنار خود برنامه می‌ماند |
| برنامه‌نویسان | کد همین مخزن | مجوز MIT |

ویندوز ۱۰ یا ۱۱ لازم است. برنامه به اینترنت نیاز ندارد و چیز دیگری هم نباید نصب کنید.
اگر ویندوز پیام «Windows protected your PC» داد، دلیلش این است که برنامه امضای دیجیتال پولی ندارد: **More info** و بعد **Run anyway** را بزنید. برای اطمینان از سالم بودن فایل، [روش کنترل](docs/faq.md) را ببینید.

## چه کارهایی می‌کند؟

- **ماه بعد با یک کلید:** `Ctrl+D` لیست را با همان افراد، دستمزدها و تعداد روز درست ماه تازه می‌سازد. `Ctrl+Shift+D` همین کار را برای همهٔ کارگاه‌ها انجام می‌دهد.
- **چند شرکت، شعبه و پیمان:** هر تعداد کارگاه و ردیف پیمان؛ جابه‌جایی با `Ctrl+O`. ساخت کارگاه تازه، همراه با آوردن افراد از کارگاه دیگر، در یک فرم انجام می‌شود.
- **بانک اطلاعات کارکنان:** جستجوی فوری، فیلتر بر اساس کارگاه، وضعیت، شغل، سن، دستمزد و نقص اطلاعات، ویرایش گروهی با پیش‌نمایش و یکی کردن افراد تکراری.
- **آوردن همهٔ اطلاعات قدیمی:** پایگاه دادهٔ لیست‌دیسک، فایل‌های `DSKKAR` و `DSKWOR`، نسخهٔ داس، XML تکمیلی و جدول شغل‌ها. نوع فایل خودکار تشخیص داده می‌شود.
- **کنترل پیش از تحویل:** کد ملی، شماره بیمه، تاریخ‌ها، روزها و مبلغ‌ها بررسی می‌شوند و با `Enter` به همان ردیف می‌روید.
- **گزارش فارسی:** لیست ماهانه، خلاصه وضعیت شعبه، ورود و خروج، سابقهٔ فرد و خلاصهٔ سال؛ چاپ، PDF و اکسل.
- **پشتیبان مطمئن:** خودکار هنگام بستن، پیش از هر کار مهم و با نسخهٔ دوم روی فلش.
- **کار کامل با صفحه‌کلید:** اگر کلیدی یادتان نبود، `Ctrl+K` را بزنید و نام کار را بنویسید.

<div align="center">

<img src="docs/images/people.png" width="49%" alt="بانک اطلاعات بیمه‌شدگان"> <img src="docs/images/printed-report.png" width="49%" alt="گزارش چاپی لیست ماهانه">
<img src="docs/images/new-workshop.png" width="40%" alt="فرم کارگاه جدید"> <img src="docs/images/command-search.png" width="40%" alt="جستجوی کارها">

</div>

## دنبال خود لیست‌دیسک (ListDisk) هستید؟

این مخزن برنامهٔ رسمی نیست. لیست‌دیسک رسمی را از [سایت تأمین اجتماعی](https://tamin.ir/News/item/116645) بگیرید. توضیح `ListDisk.exe`، `PrjList.exe` و فایل‌های `DSKKAR00.DBF` و `DSKWOR00.DBF` در [این صفحه](docs/listdisk.md) است.

## شروع در سه قدم

۱. برنامه را باز کنید و «شروع یک کارگاه جدید» یا «آوردن اطلاعات از لیست‌دیسک قدیمی» را بزنید.

۲. با `Insert` افراد را اضافه کنید و روز و دستمزد را بنویسید. همه چیز خودکار ذخیره می‌شود.

۳. با `F9` لیست را بررسی کنید و با `Ctrl+E` فایل بیمه را بسازید.

## حریم خصوصی

اطلاعات فقط روی رایانهٔ خودتان ذخیره می‌شود. برنامه هیچ اطلاعاتی نمی‌فرستد و نیازی به ثبت‌نام ندارد. فایل پشتیبان رمزگذاری نشده است؛ آن را مثل مدارک کارکنان نگه دارید.

## گزارش مشکل

در بخش [Issues](https://github.com/mehdimahdian/listyar/issues) بنویسید. **هرگز فایل واقعی یا نام، کد ملی و شماره بیمهٔ افراد را آنجا نگذارید.** اگر شعبه یا سامانه فایل را نپذیرفت، متن دقیق خطا کمک بزرگی است.

## سازنده

**محمدمهدی مهدیان** · [وب‌سایت](https://mahdian.net/) · [لینکدین](https://www.linkedin.com/in/mmahdian/) · [گیت‌هاب](https://github.com/mehdimahdian)

## مجوز

کد برنامه با مجوز [MIT](LICENSE) و قلم «وزیرمتن» با مجوز [OFL](src/ListYar.App/Fonts/OFL.txt) منتشر شده است. هیچ کد، نشان، قلم یا داده‌ای از لیست‌دیسک در این پروژه نیست؛ جدول شغل‌ها را از نسخهٔ لیست‌دیسک خودتان بیاورید.

</div>

---

**English:** ListYar is a free, offline Windows app that prepares monthly insurance lists for Iran's Social Security Organization, replacing the legacy ListDisk program. It reads ListDisk databases and DBF files (including the Iran System encoding) and writes the same exports. It is unofficial; the original ListDisk is at [tamin.ir](https://tamin.ir/News/item/116645). See [development](docs/development.md) and the [file format notes](docs/file-format.md).
