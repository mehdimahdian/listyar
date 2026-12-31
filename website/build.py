"""Turns docs/guide.md and docs/faq.md into website pages, so each text is written once."""
import hashlib
import json
import pathlib
import re

import markdown

ROOT = pathlib.Path(__file__).resolve().parent.parent
SITE = ROOT / "website"
STYLE = hashlib.sha256((SITE / "style.css").read_bytes()).hexdigest()[:8]
REPO = "https://github.com/mehdimahdian/listyar"

AUTHOR = {"@type": "Person", "name": "Mohammad Mahdi Mahdian", "alternateName": "محمدمهدی مهدیان", "url": "https://mahdian.net/",
          "sameAs": ["https://github.com/mehdimahdian", "https://www.linkedin.com/in/mmahdian/"]}
PAGES = []

HEAD = """<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{title}</title><meta name="description" content="{description}"><link rel="canonical" href="{url}">
<meta name="author" content="Mohammad Mahdi Mahdian"><meta name="robots" content="index,follow,max-image-preview:large">
<meta property="og:type" content="website"><meta property="og:site_name" content="لیست‌یار"><meta property="og:locale" content="fa_IR"><meta property="og:url" content="{url}">
<meta property="og:title" content="{title}"><meta property="og:description" content="{description}"><meta property="og:image" content="https://listdisk.ir/img/share.png"><meta property="og:image:width" content="1200"><meta property="og:image:height" content="630">
<meta name="twitter:card" content="summary_large_image"><meta name="theme-color" content="#17609c">
<link rel="icon" href="/img/icon.png"><link rel="apple-touch-icon" href="/img/icon.png"><link rel="preload" href="/fonts/Vazirmatn.woff2" as="font" type="font/woff2" crossorigin><link rel="stylesheet" href="/style.css">
<script type="application/ld+json">{data}</script></head><body><a class="skip" href="#main">رفتن به متن</a>
<header><nav class="w" aria-label="اصلی"><a class="logo" href="/"><img src="/img/icon.png" width="36" height="36" alt="">لیست‌یار</a><a href="/#download">دانلود</a><a href="/guide">راهنما</a><a href="/migrate">انتقال از لیست‌دیسک</a><a href="/#calculator">محاسبهٔ حق بیمه</a><a href="/faq">پرسش‌ها</a><a href="{repo}">گیت‌هاب</a></nav></header>
"""
FOOT = """<footer><div class="w foot"><div><strong>لیست‌یار</strong><p>نرم‌افزار آزاد با مجوز MIT. مستقل است و به سازمان تأمین اجتماعی وابسته نیست. این سایت کوکی و آمارگیر ندارد.</p></div>
<div><strong>برنامه</strong><p><a href="{repo}/releases">همهٔ نسخه‌ها در گیت‌هاب</a><br><a href="{repo}/issues">گزارش مشکل</a><br><a href="{repo}">کد برنامه</a></p></div>
<div><strong>سازنده: محمدمهدی مهدیان</strong><p><a rel="author" href="https://mahdian.net/">وب‌سایت شخصی</a><br><a rel="me" href="https://www.linkedin.com/in/mmahdian/">لینکدین</a><br><a rel="me" href="https://github.com/mehdimahdian">گیت‌هاب</a></p></div></div></footer></body></html>
""".replace("{repo}", REPO)


def page(path, title, description, body, data):
    url = "https://listdisk.ir/" + ("" if path == "index.html" else path.removesuffix(".html"))
    PAGES.append(url)
    data = json.dumps({"@context": "https://schema.org", "@graph": data}, ensure_ascii=False).replace("<", "\\u003c")
    # Fingerprinted by content, so browsers can cache the style sheet for long.
    head = HEAD.format(title=title, description=description, url=url, repo=REPO, data=data).replace("/style.css", "/style.css?v=" + STYLE)
    (SITE / path).write_text(head + body + FOOT, encoding="utf-8", newline="\n")


def document(name, title, description):
    text = (ROOT / "docs" / f"{name}.md").read_text(encoding="utf-8")
    text = re.sub(r"</?div[^>]*>", "", text)
    text = re.sub(r"\]\((guide|faq|migrate)\.md\)", r"](/\1)", text)
    md = markdown.Markdown(extensions=["tables", "sane_lists", "toc"], extension_configs={"toc": {"slugify": lambda s, _: re.sub(r"[^\w\u200c]+", "-", s).strip("-"), "toc_depth": "2-2"}})
    html = md.convert(text)
    html = re.sub(r'src="images/([\w-]+)\.png"', r'loading="lazy" src="/img/\1.webp"', html)
    data = [{"@type": "BreadcrumbList", "itemListElement": [
        {"@type": "ListItem", "position": 1, "name": "لیست‌یار", "item": "https://listdisk.ir/"}, {"@type": "ListItem", "position": 2, "name": title}]}]
    if name == "faq":
        parts = re.findall(r"<h2[^>]*>(.*?)</h2>(.*?)(?=<h2|$)", html, re.S)
        data.append({"@type": "FAQPage", "mainEntity": [{"@type": "Question", "name": q, "acceptedAnswer": {"@type": "Answer", "text": a.strip()}} for q, a in parts]})
    else:
        data.append({"@type": "TechArticle", "headline": title, "description": description, "inLanguage": "fa", "author": AUTHOR})
    page(f"{name}.html", title, description, f'<main id="main" class="w doc"><details class="toc"><summary>فهرست این صفحه</summary>{md.toc}</details>{html}</main>\n', data)


document("guide", "راهنمای ساخت لیست بیمه با لیست‌یار", "آموزش قدم‌به‌قدم نصب، ساخت لیست بیمهٔ تأمین اجتماعی، ساخت فایل DSKKAR و DSKWOR، گزارش و پشتیبان")
document("migrate", "انتقال اطلاعات از لیست‌دیسک به لیست‌یار", "انتقال کارگاه‌ها، بیمه‌شدگان و لیست‌های قبلی از لیست‌دیسک، فایل‌های DBF و کدگذاری ایران‌سیستم، بدون تایپ دوباره")
document("faq", "پرسش‌های رایج لیست‌یار", "آیا لیست‌یار رسمی است؟ فایل در سامانه پذیرفته می‌شود؟ اطلاعات کجا ذخیره می‌شود؟ پاسخ پرسش‌های رایج")
page("index.html", "لیست‌یار: برنامهٔ رایگان لیست بیمه، جایگزین لیست‌دیسک",
     "دانلود رایگان لیست‌یار برای ویندوز: ساخت لیست حق بیمهٔ تأمین اجتماعی و فایل DSKKAR و DSKWOR، با انتقال اطلاعات از لیست‌دیسک قدیمی",
     (SITE / "home.html").read_text(encoding="utf-8").replace("{repo}", REPO),
     [{"@type": "WebSite", "name": "لیست‌یار", "alternateName": "ListYar", "url": "https://listdisk.ir/", "inLanguage": "fa"},
      {"@type": "SoftwareApplication", "name": "لیست‌یار", "alternateName": "ListYar", "url": "https://listdisk.ir/", "applicationCategory": "BusinessApplication",
       "operatingSystem": "Windows 10, Windows 11", "inLanguage": "fa", "isAccessibleForFree": True, "license": "https://opensource.org/license/mit",
       "downloadUrl": f"{REPO}/releases/latest", "screenshot": "https://listdisk.ir/img/monthly-list.webp", "author": AUTHOR, "offers": {"@type": "Offer", "price": "0", "priceCurrency": "IRR"}}])

(SITE / "sitemap.xml").write_text('<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n'
                                  + "".join(f"  <url><loc>{u}</loc></url>\n" for u in sorted(PAGES)) + "</urlset>\n", encoding="utf-8", newline="\n")
