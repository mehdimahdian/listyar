"""Turns the Persian files in docs/ into website pages, so each text is written once. Needs: pip install markdown pillow"""
import hashlib
import json
import pathlib
import re
import subprocess
from datetime import date

import markdown
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent.parent
SITE = ROOT / "website"
REPO = "https://github.com/mehdimahdian/listyar"

AUTHOR = {"@type": "Person", "name": "Mohammad Mahdi Mahdian", "alternateName": "محمدمهدی مهدیان", "url": "https://mahdian.net/",
          "sameAs": ["https://github.com/mehdimahdian", "https://www.linkedin.com/in/mmahdian/"]}
PAGES = []  # (address, date of the last change, pictures)

# Every subject has the colour and icon it has in the program.
TOPICS = {
    "download": ("blue", "down", "دانلود", "نسخهٔ نصبی و بدون نصب، رایگان"),
    "calculator": ("amber", "calc", "محاسبهٔ حق بیمه", "سهم کارگر، کارفرما و بیکاری"),
    "guide": ("blue", "book", "راهنما", "نصب، اولین لیست و کارهای هر ماه"),
    "migrate": ("green", "move", "انتقال از لیست‌دیسک", "کارگاه‌ها، افراد و لیست‌های قبلی را بیاورید"),
    "companies": ("orange", "org", "برای شرکت‌ها", "چند کارگاه، شعبه و پیمان در یک برنامه"),
    "faq": ("purple", "ask", "پرسش‌ها", "پاسخ کوتاه به پرسش‌های رایج"),
    "listdisk": ("slate", "disk", "لیست‌دیسک چیست؟", "نسخهٔ رسمی و توضیح فایل‌هایش"),
    "privacy": ("teal", "lock", "حریم خصوصی", "اطلاعات شما کجا می‌ماند"),
}
NEXT = {"download": ("guide", "migrate", "faq"), "calculator": ("download", "guide", "companies"),
        "guide": ("migrate", "faq", "companies"), "migrate": ("guide", "faq", "listdisk"), "companies": ("migrate", "privacy", "guide"),
        "faq": ("guide", "migrate", "privacy"), "listdisk": ("migrate", "guide", "faq"), "privacy": ("faq", "companies", "guide")}


def changed(source):
    """The day the text itself last changed, for the sitemap."""
    git = lambda *a: subprocess.run(["git", *a, "--", source], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    return (not git("status", "--porcelain") and git("log", "-1", "--format=%cs")) or date.today().isoformat()


def versioned(html):
    """Adds a fingerprint of the content to file addresses, so browsers may keep the files for a year."""
    return re.sub(r'(?<=")/(style\.css|calc\.js)(?=")', lambda m: f"/{m[1]}?v=" + hashlib.sha256((SITE / m[1]).read_bytes()).hexdigest()[:8], html)


def picture(m):
    """Real dimensions stop the text from jumping; phones get the half-size file."""
    name = m[1]
    width, height = Image.open(SITE / "img" / f"{name}.webp").size
    small = f' srcset="/img/{name}-800.webp 800w, /img/{name}.webp {width}w" sizes="(max-width: 860px) 92vw, 800px"' if (SITE / "img" / f"{name}-800.webp").exists() else ""
    return f'loading="lazy" decoding="async" width="{width}" height="{height}"{small} src="/img/{name}.webp"'


def tile(topic):
    hue, icon, label, text = TOPICS[topic]
    return f'<a class="t-{hue}" href="/{topic}"><span class="tile"><svg class="fi"><use href="#f-{icon}"/></svg></span><strong>{label}</strong><span>{text}</span></a>'

HEAD = """<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{title}</title><meta name="description" content="{description}"><link rel="canonical" href="{url}">
<meta name="author" content="Mohammad Mahdi Mahdian"><meta name="robots" content="index,follow,max-image-preview:large">
<meta property="og:type" content="website"><meta property="og:site_name" content="لیست‌یار"><meta property="og:locale" content="fa_IR"><meta property="og:url" content="{url}">
<meta property="og:title" content="{title}"><meta property="og:description" content="{description}"><meta property="og:image" content="https://listdisk.ir/img/share.png"><meta property="og:image:width" content="1200"><meta property="og:image:height" content="630">
<meta name="twitter:card" content="summary_large_image"><meta name="theme-color" content="#0d3a61">
<link rel="icon" href="/img/icon-112.png"><link rel="apple-touch-icon" href="/img/icon.png"><link rel="preload" href="/fonts/Vazirmatn-web.woff2" as="font" type="font/woff2" crossorigin><link rel="stylesheet" href="/style.css">
<script type="application/ld+json">{data}</script></head><body><a class="skip" href="#main">رفتن به متن</a>
<header><nav class="w" aria-label="اصلی"><a class="logo" href="/"><img src="/img/icon-112.png" width="36" height="36" alt="">لیست‌یار</a><a href="/download">دانلود</a><a href="/guide">راهنما</a><a href="/migrate">انتقال از لیست‌دیسک</a><a class="more" href="/companies">برای شرکت‌ها</a><a class="more" href="/calculator">محاسبهٔ حق بیمه</a><a href="/faq">پرسش‌ها</a><a class="more" href="{repo}">گیت‌هاب</a></nav></header>
"""
FOOT = """<svg class="skyline" viewBox="0 0 1440 190" preserveAspectRatio="xMidYMax slice" aria-hidden="true">
<circle class="sun" cx="1150" cy="70" r="34"/><path class="far" d="M0 190v-50h70v-34h60v34h50V84h70v106zM420 190v-70h54V92h64v98zM780 190V96h50V70h70v120zM1180 190v-84h70v84zM1340 190v-70h100v70z"/>
<g class="smoke"><circle cx="392" cy="44" r="9"/><circle cx="406" cy="28" r="12"/><circle cx="428" cy="14" r="15"/></g>
<path class="near" d="M0 190v-26h1440v26zM60 170v-40l44-26 44 26v40zM220 170V80h60v90zM318 170v-54l40-24v24l40-24v24l40-24v78zM380 92V60h22v32zM610 170V48h72v122zM600 48h92v-8h-92zM720 170v-44h90v44zM712 128l53-26 53 26zM1000 170V92h110v78zM1250 170V72h60v98zM1276 72V48h6v24z"/>
<path class="crane" d="M900 170V36m0 6h120m-120 0h-38m0 0v14m38-28 60 14m-60-14-38 14m128 0v34m-8 0h16v14h-16zM892 60l16 16m0-16-16 16m0 8 16 16m0-16-16 16m0 8 16 16m0-16-16 16m0 8 16 16m0-16-16 16"/>
<path class="lit" d="M232 92h8v10h-8zM248 92h8v10h-8zM264 92h8v10h-8zM232 110h8v10h-8zM264 110h8v10h-8zM232 128h8v10h-8zM248 128h8v10h-8zM264 128h8v10h-8zM232 146h8v10h-8zM248 146h8v10h-8zM622 60h8v10h-8zM638 60h8v10h-8zM654 60h8v10h-8zM670 60h8v10h-8zM638 78h8v10h-8zM654 78h8v10h-8zM670 78h8v10h-8zM622 96h8v10h-8zM638 96h8v10h-8zM654 96h8v10h-8zM622 114h8v10h-8zM638 114h8v10h-8zM654 114h8v10h-8zM670 114h8v10h-8zM622 132h8v10h-8zM654 132h8v10h-8zM670 132h8v10h-8zM622 150h8v10h-8zM638 150h8v10h-8zM654 150h8v10h-8zM670 150h8v10h-8zM1010 104h10v10h-10zM1030 104h10v10h-10zM1050 104h10v10h-10zM1070 104h10v10h-10zM1010 124h10v10h-10zM1030 124h10v10h-10zM1070 124h10v10h-10zM1090 124h10v10h-10zM1010 144h10v10h-10zM1030 144h10v10h-10zM1050 144h10v10h-10zM1070 144h10v10h-10zM1090 144h10v10h-10zM1262 84h8v10h-8zM1278 84h8v10h-8zM1294 84h8v10h-8zM1262 102h8v10h-8zM1278 102h8v10h-8zM1294 102h8v10h-8zM1262 120h8v10h-8zM1294 120h8v10h-8zM1262 138h8v10h-8zM1278 138h8v10h-8zM1294 138h8v10h-8zM1278 156h8v10h-8zM1294 156h8v10h-8zM92 140h24v30H92zM336 132h14v14h-14zM364 132h14v14h-14zM392 132h14v14h-14zM750 140h30v30h-30z"/>
<g class="tree"><path d="M184 170v-16m346 16v-18m44 18v-14m584 14v-18m52 18v-14m172 14v-18"/><circle cx="184" cy="144" r="13"/><circle cx="530" cy="140" r="15"/><circle cx="574" cy="146" r="12"/><circle cx="1158" cy="140" r="15"/><circle cx="1210" cy="146" r="12"/><circle cx="1382" cy="140" r="15"/></g></svg>
<footer><svg class="sprite" width="0" height="0" aria-hidden="true"><defs>
<symbol id="f-down" viewBox="0 0 24 24"><path d="M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4"/></symbol><symbol id="f-box" viewBox="0 0 24 24"><path d="M12 3 4 7v10l8 4 8-4V7zM4 7l8 4 8-4M12 11v10"/></symbol>
<symbol id="f-bug" viewBox="0 0 24 24"><path d="M4 5h16v11H9l-5 4zM12 8v3m0 2.5v.1"/></symbol><symbol id="f-code" viewBox="0 0 24 24"><path d="m8 7-5 5 5 5m8-10 5 5-5 5M14 4l-4 16"/></symbol>
<symbol id="f-book" viewBox="0 0 24 24"><path d="M12 6c-2-2-5-2-8-2v14c3 0 6 0 8 2 2-2 5-2 8-2V4c-3 0-6 0-8 2zm0 0v14"/></symbol><symbol id="f-move" viewBox="0 0 24 24"><path d="M4 8h15m-4-4 4 4-4 4M20 16H5m4-4-4 4 4 4"/></symbol>
<symbol id="f-ask" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M9.5 9.5a2.5 2.5 0 1 1 3.6 2.2c-.8.4-1.1.9-1.1 1.8m0 3v.1"/></symbol><symbol id="f-calc" viewBox="0 0 24 24"><path d="M5 3h14v18H5zM8 7h8M8 12h.1m3.9 0h.1m3.9 0h.1M8 16h.1m3.9 0h.1m3.9 0h.1"/></symbol>
<symbol id="f-web" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18"/></symbol><symbol id="f-in" viewBox="0 0 24 24"><rect x="3" y="3" width="18" height="18" rx="3"/><path d="M7.5 10.5V17m0-9.6v.1M11.500 17v-6.500m0 3c0-4 5-4 5 0V17"/></symbol>
<symbol id="f-git" viewBox="0 0 16 16"><path class="solid" d="M8 0C3.580 0 0 3.580 0 8c0 3.540 2.290 6.530 5.470 7.590.4.070.550-.170.550-.380 0-.190-.010-.820-.010-1.490-2.010.370-2.530-.490-2.690-.940-.090-.230-.480-.940-.820-1.130-.280-.150-.680-.520-.010-.530.630-.010 1.080.580 1.230.820.720 1.210 1.870.870 2.330.660.070-.520.280-.870.510-1.070-1.780-.2-3.640-.890-3.640-3.950 0-.870.310-1.590.820-2.150-.080-.2-.360-1.020.080-2.120 0 0 .670-.210 2.200.820.640-.180 1.320-.270 2-.270s1.360.090 2 .270c1.530-1.040 2.200-.820 2.200-.820.440 1.100.160 1.920.080 2.120.510.560.820 1.270.820 2.150 0 3.070-1.870 3.750-3.650 3.950.290.250.540.730.540 1.480 0 1.070-.010 1.930-.010 2.200 0 .210.150.460.550.380A8.010 8.010 0 0 0 16 8c0-4.420-3.580-8-8-8z"/></symbol>
<symbol id="f-usb" viewBox="0 0 24 24"><path d="M7.5 9h9v10a2.5 2.5 0 0 1-2.5 2.5h-4a2.5 2.5 0 0 1-2.5-2.5zM9 9V3h6v6M11 5.5v1m2-1v1"/></symbol><symbol id="f-disk" viewBox="0 0 24 24"><path d="M4 4h13l3 3v13H4zM8 4v5h8V4M8 20v-7h8v7"/></symbol><symbol id="f-org" viewBox="0 0 24 24"><path d="M4 21V5l8-2v18M12 9h8v12M2 21h20M7 8h2M7 12h2M7 16h2M15 13h2M15 17h2"/></symbol><symbol id="f-lock" viewBox="0 0 24 24"><path d="M5 11h14v10H5zM8 11V8a4 4 0 0 1 8 0v3M12 15v2"/></symbol><symbol id="f-free" viewBox="0 0 24 24"><path d="M12 20S4 15 4 9a4 4 0 0 1 8-1.500A4 4 0 0 1 20 9c0 6-8 11-8 11z"/></symbol><symbol id="f-info" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 11v5m0-8.500v.1"/></symbol></defs></svg>
<div class="w foot"><div class="brand"><p class="f-logo"><img src="/img/icon-112.png" width="52" height="52" alt="">لیست‌یار</p><p>لیست بیمهٔ هر ماه، ساده و رایگان؛ از کارگاه کوچک تا شرکت چند شعبه.</p><p><a class="f-get" href="/download"><svg class="fi"><use href="#f-down"/></svg>دانلود رایگان</a></p></div>
<nav aria-label="برنامه"><h2>برنامه</h2><a href="/download"><svg class="fi"><use href="#f-down"/></svg>دانلود</a><a href="{repo}/releases"><svg class="fi"><use href="#f-box"/></svg>همهٔ نسخه‌ها</a><a href="{repo}/issues"><svg class="fi"><use href="#f-bug"/></svg>گزارش مشکل</a><a href="{repo}"><svg class="fi"><use href="#f-code"/></svg>کد برنامه</a><a href="/companies"><svg class="fi"><use href="#f-org"/></svg>برای شرکت‌ها</a><a href="/privacy"><svg class="fi"><use href="#f-lock"/></svg>حریم خصوصی</a></nav>
<nav aria-label="آموزش"><h2>آموزش</h2><a href="/guide"><svg class="fi"><use href="#f-book"/></svg>راهنما</a><a href="/migrate"><svg class="fi"><use href="#f-move"/></svg>انتقال از لیست‌دیسک</a><a href="/listdisk"><svg class="fi"><use href="#f-disk"/></svg>لیست‌دیسک چیست؟</a><a href="/faq"><svg class="fi"><use href="#f-ask"/></svg>پرسش‌ها</a><a href="/calculator"><svg class="fi"><use href="#f-calc"/></svg>محاسبهٔ حق بیمه</a></nav>
<nav aria-label="سازنده"><h2>محمدمهدی مهدیان</h2><a rel="author" href="https://mahdian.net/"><svg class="fi"><use href="#f-web"/></svg>وب‌سایت شخصی</a><a rel="me" href="https://www.linkedin.com/in/mmahdian/"><svg class="fi"><use href="#f-in"/></svg>لینکدین</a><a rel="me" href="https://github.com/mehdimahdian"><svg class="fi"><use href="#f-git"/></svg>گیت‌هاب</a></nav></div>
<ul class="w trust"><li><svg class="fi"><use href="#f-free"/></svg>نرم‌افزار آزاد با مجوز MIT</li><li><svg class="fi"><use href="#f-lock"/></svg>بدون کوکی و آمارگیر</li><li><svg class="fi"><use href="#f-info"/></svg>مستقل؛ وابسته به سازمان تأمین اجتماعی نیست</li></ul></footer></body></html>
""".replace("{repo}", REPO)


def page(path, title, description, body, data, listed=True, source=""):
    url = "https://listdisk.ir/" + ("" if path == "index.html" else path.removesuffix(".html"))
    if listed:
        PAGES.append((url, changed(source), list(dict.fromkeys(re.findall(r'<img [^>]*?src="(/img/[\w-]+\.webp)"', body)))))
    data = json.dumps({"@context": "https://schema.org", "@graph": data}, ensure_ascii=False).replace("<", "\\u003c")
    head = HEAD.format(title=title, description=description, url=url, repo=REPO, data=data)
    head = head.replace(f'href="/{path.removesuffix(".html")}"', f'aria-current="page" href="/{path.removesuffix(".html")}"')
    if not listed:
        head = head.replace("index,follow,max-image-preview:large", "noindex").replace(f'<link rel="canonical" href="{url}">', "")
    (SITE / path).write_text(versioned(head + body + FOOT), encoding="utf-8", newline="\n")


def document(name, title, description):
    text = (ROOT / "docs" / f"{name}.md").read_text(encoding="utf-8")
    text = re.sub(r"</?div[^>]*>", "", text)
    text = re.sub(r"\]\((" + "|".join(TOPICS) + r")\.md\)", r"](/\1)", text)
    md = markdown.Markdown(extensions=["tables", "sane_lists", "toc"], extension_configs={"toc": {"slugify": lambda s, _: re.sub(r"[^\w\u200c]+", "-", s).strip("-"), "toc_depth": "2-2"}})
    html = md.convert(text)
    home = (SITE / "home.html").read_text(encoding="utf-8").replace("{repo}", REPO)
    script = '<script src="/calc.js" defer></script>' if "<!-- calculator -->" in html else ""
    html = re.sub(r"<p><a[^>]*>[^<]*</a><!-- calculator --></p>", lambda _: re.search(r'<form class="calc".*?</form>', home, re.S)[0], html)
    html = html.replace("<!-- downloads -->", re.search(r'<div class="dl">.*?</a></div>', home, re.S)[0]
                        .replace('class="i"', 'class="fi"').replace("#i-install", "#f-down").replace("#i-usb", "#f-usb").replace("#i-code", "#f-code"))
    html = re.sub(r'src="images/([\w-]+)\.png"', picture, html)
    data = [{"@type": "BreadcrumbList", "itemListElement": [
        {"@type": "ListItem", "position": 1, "name": "لیست‌یار", "item": "https://listdisk.ir/"}, {"@type": "ListItem", "position": 2, "name": TOPICS[name][2], "item": f"https://listdisk.ir/{name}"}]}]
    if name in ("faq", "listdisk", "companies"):
        parts = re.findall(r"<h2[^>]*>(.*?)</h2>(.*?)(?=<h2|$)", html, re.S)
        data.append({"@type": "FAQPage", "mainEntity": [{"@type": "Question", "name": q, "acceptedAnswer": {"@type": "Answer", "text": a.strip()}} for q, a in parts]})
    else:
        data.append({"@type": "TechArticle", "headline": title, "description": description, "inLanguage": "fa", "author": AUTHOR})
    hue, icon, label, _ = TOPICS[name]
    # The heading and the opening paragraph go into the coloured band; each section becomes a card.
    title_text, lead, rest = re.match(r"\s*<h1[^>]*>(.*?)</h1>\s*(?:<p>(.*?)</p>)?(.*)", html, re.S).groups()
    before, *sections = re.split(r"(?=<h2)", rest)
    english = lambda s: ' lang="en" dir="ltr"' if "in English</h2>" in s else ""
    cards = (f'<div class="intro">{before}</div>' if before.strip() else "") + "".join(f'<section class="card"{english(s)}>{s.strip()}</section>\n' for s in sections)
    contents = md.toc.replace('<div class="toc">', "").replace("</div>", "")
    body = f"""<main id="main" class="doc t-{hue}"><div class="band"><div class="w"><p class="crumb"><a href="/">لیست‌یار</a> ‹ {label}</p>
<div class="band-title"><span class="tile"><svg class="fi"><use href="#f-{icon}"/></svg></span><h1>{title_text}</h1></div>{f'<p class="lead">{lead}</p>' if lead else ''}</div></div>
<div class="w doc-grid"><nav class="side" aria-label="بخش‌های این صفحه"><strong>در این صفحه</strong>{contents}</nav><div><details class="toc"><summary>فهرست این صفحه</summary>{contents}</details>
{cards}<nav class="next" aria-label="صفحه‌های مرتبط"><h2>بعد از این</h2><div class="tiles">{"".join(tile(t) for t in NEXT[name])}</div></nav></div></div></main>{script}
"""
    page(f"{name}.html", title, description, body, data, source=f"docs/{name}.md")


document("download", "دانلود لیست‌یار برای ویندوز: نسخهٔ نصبی و بدون نصب", "دانلود رایگان لیست‌یار، برنامهٔ ساخت لیست بیمه و جایگزین لیست‌دیسک، برای ویندوز ۱۰ و ۱۱؛ راهنمای نصب، هشدار ویندوز و کنترل سالم بودن فایل")
document("calculator", "محاسبهٔ آنلاین حق بیمهٔ تأمین اجتماعی | لیست‌یار", "محاسبهٔ رایگان و آنلاین حق بیمه: سهم کارگر ۷٪، سهم کارفرما ۲۰٪ و بیمهٔ بیکاری ۳٪ از دستمزد روزانه، روزهای کارکرد و مزایای مشمول، با مثال")
document("guide", "راهنمای ساخت لیست بیمه با لیست‌یار", "آموزش قدم‌به‌قدم نصب، ساخت لیست بیمهٔ تأمین اجتماعی، ساخت فایل DSKKAR و DSKWOR، گزارش و پشتیبان")
document("migrate", "انتقال اطلاعات از لیست‌دیسک به لیست‌یار", "انتقال کارگاه‌ها، بیمه‌شدگان و لیست‌های قبلی از لیست‌دیسک، فایل‌های DBF و کدگذاری ایران‌سیستم، بدون تایپ دوباره")
document("faq", "پرسش‌های رایج لیست‌یار", "آیا لیست‌یار رسمی است؟ فایل در سامانه پذیرفته می‌شود؟ اطلاعات کجا ذخیره می‌شود؟ پاسخ پرسش‌های رایج")
document("privacy", "حریم خصوصی لیست‌یار | Privacy policy", "لیست‌یار اطلاعات کارگاه و کارکنان را فقط روی رایانهٔ خودتان نگه می‌دارد و چیزی از آن به سازنده نمی‌فرستد.")
document("companies", "نرم‌افزار لیست بیمه برای شرکت‌های بزرگ و پیمانکاران | لیست‌یار", "لیست بیمهٔ چند شرکت، شعبه و ردیف پیمان در یک برنامهٔ رایگان و آفلاین: ساخت یک‌جای فایل DSKKAR و DSKWOR، ورود از اکسل، ویرایش گروهی و کد باز")
document("listdisk", "لیست‌دیسک (ListDisk): دانلود رسمی، فایل‌ها و جایگزین", "لیست‌دیسک یا ListDisk تأمین اجتماعی چیست، نسخهٔ رسمی را از کجا دانلود کنم، ListDisk.exe کجاست و فایل‌های DSKKAR00 و DSKWOR00 چه هستند")
page("404.html", "صفحه پیدا نشد | لیست‌یار", "این صفحه در سایت لیست‌یار نیست.", f"""<main id="main" class="doc t-blue"><div class="band"><div class="w"><div class="band-title"><span class="tile"><svg class="fi"><use href="#f-ask"/></svg></span><h1>این صفحه پیدا نشد</h1></div><p class="lead">شاید نشانی اشتباه نوشته شده یا صفحه جابه‌جا شده است.</p></div></div>
<div class="w next"><h2>یکی از این‌ها را می‌خواستید؟</h2><div class="tiles">{"".join(tile(t) for t in ("download", "guide", "migrate", "calculator", "faq", "companies"))}</div><p><a class="b p" href="/">صفحهٔ اصلی</a></p></div></main>
""", [], listed=False)
page("index.html", "لیست‌یار: جایگزین رایگان لیست‌دیسک (ListDisk) برای لیست بیمه",
     "دانلود رایگان لیست‌یار برای ویندوز: ساخت لیست حق بیمهٔ تأمین اجتماعی و فایل DSKKAR و DSKWOR، با انتقال اطلاعات از لیست‌دیسک (ListDisk) قدیمی",
     (SITE / "home.html").read_text(encoding="utf-8").replace("{repo}", REPO).replace("{tiles}", "".join(tile(t) for t in ("guide", "migrate", "companies", "calculator", "faq", "listdisk"))),
     [{"@type": "WebSite", "name": "لیست‌یار", "alternateName": "ListYar", "url": "https://listdisk.ir/", "inLanguage": "fa"},
      {"@type": "SoftwareApplication", "name": "لیست‌یار", "alternateName": "ListYar", "url": "https://listdisk.ir/", "applicationCategory": "BusinessApplication",
       "operatingSystem": "Windows 10, Windows 11", "inLanguage": "fa", "isAccessibleForFree": True, "license": "https://opensource.org/license/mit",
       "downloadUrl": f"{REPO}/releases/latest", "screenshot": "https://listdisk.ir/img/monthly-list.webp", "author": AUTHOR, "offers": {"@type": "Offer", "price": "0", "priceCurrency": "IRR"}}], source="website/home.html")

ENTRIES = "".join(f"  <url>\n    <loc>{url}</loc>\n    <lastmod>{day}</lastmod>\n"
                  + "".join(f"    <image:image><image:loc>https://listdisk.ir{i}</image:loc></image:image>\n" for i in images) + "  </url>\n" for url, day, images in sorted(PAGES))
(SITE / "sitemap.xml").write_text('<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:image="http://www.google.com/schemas/sitemap-image/1.1">\n'
                                  + ENTRIES + "</urlset>\n", encoding="utf-8", newline="\n")
