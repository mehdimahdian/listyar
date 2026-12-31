# Development

Requires Windows and the .NET 10 SDK.

```powershell
dotnet test tests/ListYar.Tests     # unit tests
dotnet run --project src/ListYar.App
./build.ps1 -Version 0.1.0          # tests, then dist/: installer, portable zip, checksums
python website/build.py             # rebuilds the website's guide and FAQ from docs/ (needs: pip install markdown)
```

| Folder | Contents |
|---|---|
| `src/ListYar.Core` | Everything without a user interface: storage, calculations, import, export, reports, backups |
| `src/ListYar.App` | The WPF application |
| `tests/ListYar.Tests` | Unit tests, using invented people only |
| `installer` | WiX project for the per-user MSI |
| `website` | Static site for listdisk.ir |

- **32-bit:** the app is built for x86 because the Access driver included with Windows, needed for old `.mdb` files, exists only in 32-bit. It runs on 64-bit Windows.
- **Storage:** one SQLite file in `%LOCALAPPDATA%\ListYar`, or in `Data` next to the program when `portable.txt` is present. A backup is a verified copy of that file.
- **Money:** whole rials in `long`; premiums are rounded per person.
- **File formats:** see [file-format.md](file-format.md).
- **Privacy:** never commit real lists. `.gitignore` excludes ListDisk databases and exports, but check before pushing.

Pushing a tag such as `v0.1.0` builds and publishes a release through GitHub Actions.
