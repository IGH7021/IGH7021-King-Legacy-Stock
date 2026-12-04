# King Legacy Stock for Windows

King Legacy Stock for Windows packages the website's HTML, CSS, JavaScript, and image assets inside a WPF desktop application using WebView2. It shows the website's complete interface rather than a partial native rewrite. A loopback-only local server serves the installed frontend and forwards its `/api/*` requests to the existing shared service, so the website and app use the same account data. Its fixed local origin keeps login and settings data available between app launches.

## Local account data

The desktop app stores a separate JSON copy of each account's store state (products, sales, orders, recipes, and settings) under the selected folder in `KingLegacyStock\Accounts`. The default location is `%LOCALAPPDATA%\KingLegacyStock\Data`; change it in **Settings → General → Local data storage**. Choosing another folder copies existing local account files there and keeps the originals in place. Files are named with a hash of the account ID rather than personal details.

The local files are an additional copy; account state still syncs with Supabase for use on the website and other devices. The app checks for remote changes every 30 seconds instead of every 5 seconds. Login, access keys, profile details, and community features remain online. The local JSON files are not encrypted, so choose a folder protected by your Windows account.

The installer includes only the website frontend files required at runtime; it does not include `.env`, server credentials, database files, or `.git` history. Microsoft Edge WebView2 Runtime is required.

## Build the installer

On Windows with the .NET 10 SDK:

```powershell
.\desktop\build-installer.ps1
```

The self-contained installer is written to `desktop\dist\KingLegacyStock-Setup.exe`. It installs the app and packaged website under the current user's Local AppData Programs folder and adds a Start Menu shortcut. When it detects an existing default or legacy installation, it preselects that location and labels the action as an update so the new version replaces the old one instead of creating another copy. Close the app before running the installer. Existing files outside `wwwroot` are preserved.
