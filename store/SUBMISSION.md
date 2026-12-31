# Publishing ListYar in the Microsoft Store

The account, identity check, agreements and final Submit button belong to the publisher. Everything else is in this folder.

## 1. Reserve the name

In Partner Center: **Apps and games** > **New product** > **MSIX or PWA app** > reserve `ListYar`. If it is taken, reserve another name and change both `DisplayName` values in `AppxManifest.xml` to match it exactly.

## 2. Copy the identity

Open **Product identity** and copy three values, exactly as shown, into `identity.json`. They are public values, not passwords.

| Partner Center | identity.json |
|---|---|
| Package/Identity/Name | `Name` |
| Package/Identity/Publisher | `Publisher` |
| Package/Properties/PublisherDisplayName | `PublisherDisplayName` |

## 3. Build

```powershell
.\store\build-store.ps1 -Version 0.3.0
```

Upload the `.msix` from `dist-store`. A file with `TEST` in its name still has the placeholder identity and will be refused. Do not sign the package; Microsoft signs it. Store versions cannot start with 0, so app version 0.3.0 becomes package version 1.3.0.0.

Every push that changes the app also installs, starts and removes the package on a disposable machine and runs the Windows App Certification Kit (`.github/workflows/store.yml`).

## 4. Fill in the submission

| Page | Answer |
|---|---|
| Price | Free, no trial |
| Category | Business; for the subcategory, choose accounting and finance if offered |
| Accesses, collects or transmits personal information | Yes. It handles employee records on the user's computer; nothing is sent to the developer |
| Privacy policy | https://listdisk.ir/privacy |
| Website | https://listdisk.ir |
| Support contact | https://github.com/mehdimahdian/listyar/issues, or an address you are happy to make public |
| System requirements | Keyboard and mouse |
| Age rating | Answer the questionnaire truthfully: no violence, gambling, purchases, user-to-user contact or location sharing |
| Store listings | Persian from `listing-fa.md`, English from `listing-en.md` |
| Screenshots | `images/1-…png` to `images/7-…png`, the same set for both languages |
| Store logos | `images/poster-1440x2160.png`, `images/box-art-2160x2160.png`, `images/tile-icon-300x300.png` |
| 16:9 super hero art | `images/hero-1920x1080-no-text.png` |

## 5. Why the app needs runFullTrust

Paste this where Partner Center asks about the restricted capability:

> ListYar is an existing Win32 desktop application (WPF, .NET) packaged as MSIX. It needs runFullTrust to run as a normal desktop process. It reads the legacy ListDisk Access databases through the 32-bit Jet OLE DB provider included with Windows, and opens and saves DBF, Excel and PDF files in folders the user chooses. It does not run elevated, install services or drivers, or change system settings.

## 6. Notes for certification

> The interface is in Persian (right to left). No account, internet connection or special hardware is needed.
>
> To test: on the start page choose the first card, "شروع یک کارگاه جدید" (Start a new workplace), and enter any name with a 10-digit code such as 0123456789. In the monthly list press Insert to add a person. F9 checks the list, F7 opens a printable report, Ctrl+E creates the insurance files and Ctrl+K searches every command.
>
> ListYar is an independent open-source app. It is not affiliated with Iran's Social Security Organization, and its listing and website say so.
>
> User data is kept in %USERPROFILE%\ListYar so that removing the app does not erase legally important insurance records. The privacy policy explains how to delete it.
