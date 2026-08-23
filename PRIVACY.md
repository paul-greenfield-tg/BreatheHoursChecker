# Privacy policy

Last updated: 23 August 2026

Breathe Hours Checker is designed to process timesheet information locally on
the user's Windows computer.

## Information processed

The application processes:

- the Breathe HR email address entered by the user;
- the Breathe HR password entered by the user;
- shift dates, start and end times, statuses, breaks, and recorded hours read
  from the user's Breathe HR timesheet; and
- the start time and shift corrections entered by the user in the application.

## Network use

When the user starts an hours check, the application uses Playwright with the
locally installed stable Microsoft Edge browser to connect to Breathe HR at
`hr.breathehr.com` and `rota.breathehr.com`. The email address and password are
sent to Breathe HR solely to perform the login.
Breathe's pages may load their own supporting resources in the same way as when
they are opened in a normal web browser.

The application does not send credentials, timesheet information, analytics,
or telemetry to the developer or to a developer-operated service. The GitHub
source link is opened only when the user clicks it.

## Local storage

The email address and non-secret preferences are stored in:

`%APPDATA%\BreatheHoursChecker\settings.json`

The password is not stored unless the user selects **Remember password securely
on this computer**. When selected, it is stored as a generic credential in
Windows Credential Manager for the current Windows user. It is never written
to `settings.json`. Clearing the checkbox removes the saved credential.

The application does not maintain a separate local copy of the imported
timesheet after it closes.

## Removing stored information

- Clear **Remember password securely on this computer** to remove the saved
  password from Windows Credential Manager.
- Delete `%APPDATA%\BreatheHoursChecker\settings.json` to remove the saved email
  address and preferences.
- Uninstalling the application removes installed program and browser files.

## Third-party services

Breathe HR processes login and timesheet data under the policies applicable to
the user's Breathe account. GitHub processes visits to the public source-code
repository under GitHub's own privacy statement.

## Changes

Material changes to this policy will be committed publicly and included with a
new application release.
