# Releases

A release is a version `X.Y.Z` of Play'Up, published on [GitHub](https://github.com/sandre58/MyClub/releases) from a tag `vX.Y.Z`.

| Artifact | Content |
| :------- | :------ |
| `ghcr.io/sandre58/myclub-playup:X.Y.Z` | Container image. There is no `latest` tag |
| `playup-docker-X.Y.Z.zip` | Compose file naming that image, and its scripts ([install with Docker](install-docker.md)) |
| `playup-win-x64-X.Y.Z.zip` | Application and PostgreSQL ([install on Windows without Docker](install-windows.md)) |
| `SHA256SUMS.txt` | Checksums of the archives |

The version is in the file names, the image label, `release.json` (beside the application) and the first lines of the application log. Only the latest release receives security fixes.

## Publish

1. Choose the version ([Semantic Versioning](https://semver.org)). Below `1.0.0`, a minor version may break.
2. Check that the CI run of the commit of `main` to release has succeeded.
3. Tag that commit and push the tag:

   ```bash
   git tag v0.1.0 <commit>
   git push origin v0.1.0
   ```

The `Play'Up — Release` workflow refuses a commit that is not on `main` or has no successful CI run. It builds the web client once, checks both ways of running, and publishes only if all checks pass.

After the **first** release, make the `myclub-playup` package public in its GitHub settings, or the image cannot be pulled without signing in.

## Rules once a release exists

- A migration that a release contains is never regenerated or edited: installations have applied it. A change is a new migration.
- The CI installs the latest release and updates it with the package it builds.

## When the installation is checked

The CI jobs `Docker — Production stack`, `Windows — Portable package` and `Docker — Restore a portable backup` run on every push to `main`. On a pull request, they run only when it changes a path selected by `.github/scripts/needs-delivery-checks.sh`; otherwise they are skipped, which counts as passed. Start the CI by hand on a branch to run them anyway.
