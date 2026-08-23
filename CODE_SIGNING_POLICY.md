# Code signing policy

## Current status

The project is preparing an application for SignPath Foundation open-source
code signing. Builds are currently unsigned and must not be represented as
signed until the signing workflow verifies a valid Authenticode signature.

Free code signing provided by SignPath.io, certificate by SignPath Foundation.

## Repository and release integrity

- Canonical repository:
  `https://github.com/paul-greenfield-tg/BreatheHoursChecker`
- Official binaries are built from a versioned Git tag on a GitHub-hosted
  Windows runner.
- The signed-release workflow refuses to publish when SignPath configuration is
  absent or when Windows does not validate the returned signature.
- Releases include the setup executable and a SHA-256 digest.
- Signing keys are not stored in this repository or on maintainer computers.

## Team roles

- Committers and reviewers: Paul Greenfield (`@paul-greenfield-tg`)
- Approvers: Paul Greenfield (`@paul-greenfield-tg`)

As the project gains additional maintainers, changes submitted by people who
do not have commit access must be reviewed before merge. Signing approval is a
separate explicit release decision.

## Privacy

The project's privacy guarantees and network behavior are documented in
[PRIVACY.md](PRIVACY.md). The program transfers information only when requested
by the user to perform the Breathe HR login and timesheet check.

## Signing scope

The project signs only artifacts produced from this repository's release
workflow. Third-party binaries bundled with the installer retain their own
publisher and licence information and are not re-signed as project binaries.
