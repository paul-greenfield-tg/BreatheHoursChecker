# Breathe Hours Checker

Breathe Hours Checker is a small Windows application that reads the current
week's timesheet from Breathe HR and calculates a suggested Friday finish time.
It accounts for unpaid lunch breaks and lets the user review or correct the
times imported from Breathe before recalculating.

## Features

- Reads the last seven days from the signed-in user's Breathe timesheet.
- Calculates progress against a 37-hour-30-minute working week.
- Includes Friday's 30-minute lunch when calculating the finish clock time.
- Shows missing weekdays and lets the user credit each as a normal 7h 30m day
  or enter custom credited hours.
- Prefills today's start time from the average completed start time that week.
- Can run the browser visibly or headlessly.
- Can remember the Breathe password in Windows Credential Manager when the user
  explicitly opts in. The password is never written to the settings JSON file.

## Privacy

The application has no telemetry and sends no credentials or timesheet data to
the developer. Login details are sent only to Breathe HR as required to sign in.
See the full [privacy policy](PRIVACY.md).

## Installation

Download `BreatheHoursChecker-Setup-<version>.exe` from the project's GitHub
Releases page. The installer is self-contained and does not require a separate
.NET installation. It uses the stable Microsoft Edge browser already included
with supported Windows installations, so it does not bundle another browser.

For distribution without an installer, use
`BreatheHoursChecker-Portable-<version>.exe`. It is a single self-contained
file; on first launch, .NET extracts its bundled Playwright driver to the
current user's temporary application cache. Microsoft Edge must still be
installed.

Until the code-signing application is approved, Windows may display an unknown
publisher or SmartScreen warning. The status is documented in the
[code-signing policy](CODE_SIGNING_POLICY.md).

## Build from source

Requirements:

- Windows x64
- Microsoft Edge (stable channel)
- .NET 10 SDK
- Inno Setup 6
- Internet access for the initial NuGet restore

Build the application:

```powershell
dotnet build BreatheHoursChecker.csproj -c Release
```

Build the self-contained installer:

```powershell
pwsh -NoProfile -File .\build-installer.ps1
```

The installer is written to
`artifacts\installer\BreatheHoursChecker-Setup-<version>.exe`, and the portable
single-file build is written to
`artifacts\portable\BreatheHoursChecker-Portable-<version>.exe`.

## Release process

1. Update the version in `BreatheHoursChecker.csproj`.
2. Commit the release and create a matching `v<version>` Git tag.
3. Run the `Signed release` GitHub Actions workflow for that tag.
4. The workflow builds on a GitHub-hosted Windows runner, submits the installer
   to SignPath, verifies the returned Authenticode signature, and creates or
   updates the GitHub release.

Unsigned build artifacts can be produced manually with the `Build Windows
installer` workflow. That workflow never publishes a release.

## Security and signing

Security reports and the signing process are documented in [SECURITY.md](SECURITY.md)
and [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

## Licence

The application source is available under the [MIT licence](LICENSE).
Redistributed third-party components remain subject to their respective
licences and notices.
