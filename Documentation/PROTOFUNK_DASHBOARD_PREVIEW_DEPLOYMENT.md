# Protofunk dashboard preview deployment

The branch `feature/db-usertest` can publish its optimized WebGL build to the
external repository `Protofunk/twin-dashboard`. The deployment reuses the same
production-equivalent artifact as NL3D `main`; it does not use Unity's
`-Development` or `-AllowDebugging` flags.

The preview URL is:

`https://protofunk.github.io/twin-dashboard/`

## Repository setup

1. Create the public repository `Protofunk/twin-dashboard`.
2. Add a repository-specific SSH deploy key with write access.
3. Store the matching private key in `Netherlands3D/twin` as the Actions secret
   `PROTOFUNK_DASHBOARD_PAGES_DEPLOY_KEY`.
4. Add the Actions variable `PROTOFUNK_DASHBOARD_PAGES_ENABLED` with value `true`.
5. Configure GitHub Pages in `Protofunk/twin-dashboard` to deploy from the
   `gh-pages` branch and repository root after the first deployment creates it.

The key is restricted to `Protofunk/twin-dashboard`; the Reallocate repository,
NL3D production deployment, Docker image, and source branches are not modified.
