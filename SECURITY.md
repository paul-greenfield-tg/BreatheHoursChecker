# Security policy

## Supported versions

Security fixes are provided for the latest published release.

## Reporting a vulnerability

Please use GitHub's private vulnerability reporting feature for this repository:

`https://github.com/paul-greenfield-tg/BreatheHoursChecker/security/advisories/new`

Do not include passwords, Breathe HR session data, or personal timesheet data in
a public GitHub issue. Include the affected version, reproduction steps, and
the expected impact in the private report.

## Credential handling

Passwords are held only long enough to authenticate to Breathe HR. Optional
persistence uses Windows Credential Manager for the current user. Passwords
must never be logged, committed, included in build artifacts, or stored in the
JSON settings file.
