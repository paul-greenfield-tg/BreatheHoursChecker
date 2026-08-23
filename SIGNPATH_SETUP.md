# SignPath setup checklist

This file records the one-time steps that require the repository owner's
identity, consent, and SignPath account.

1. Confirm the repository is public and that the MIT licence, privacy policy,
   security policy, and code-signing policy are visible on the default branch.
2. Publish an initial release so the project is demonstrably released in the
   same Windows installer format that will later be signed.
3. Apply at `https://signpath.org/` and provide the canonical repository URL.
4. Install the SignPath GitHub App for this repository when requested.
5. In SignPath, configure an artifact for an Inno Setup Windows executable and
   an Authenticode signing policy with origin verification.
6. Create a GitHub environment named `code-signing`. Require manual approval
   for that environment if the account supports environment protection rules.
7. Add the API token as the environment secret `SIGNPATH_API_TOKEN`.
8. Add these environment variables using values supplied by SignPath:
   - `SIGNPATH_ORGANIZATION_ID`
   - `SIGNPATH_PROJECT_SLUG`
   - `SIGNPATH_SIGNING_POLICY_SLUG`
9. Update the **Current status** section in `CODE_SIGNING_POLICY.md` after
   approval and remove the unsigned-build warning from `README.md`.
10. Create and push a version tag, then manually run the `Signed release`
    workflow with that tag.

The workflow will not create or update a release if configuration is missing
or the returned Authenticode signature is not valid.
