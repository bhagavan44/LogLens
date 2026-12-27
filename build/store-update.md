# Approving a Log Lens Store update

Publishing a stable GitHub release starts preparation. The tag must be `vMAJOR.MINOR.PATCH`,
point to a commit on `main` containing the workflow and packaging scripts, and match
`Directory.Build.props`. Drafts and prereleases do not build. A tag push alone does nothing.

Release Please publishes with the `RELEASE_PLEASE_TOKEN` repository secret. GitHub
[suppresses downstream workflow runs](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow)
for releases published with the default `GITHUB_TOKEN`, which is the fallback when the secret is
missing: the release succeeds, but this workflow does not start. Use a fine-grained personal access
token for this repository with read and write access to Contents, Issues and Pull requests, and
renew it before it expires. There is no manual dispatch or push fallback.

## Before enabling submissions

- Leave the repository Actions variable `STORE_LIVE_VERSION` unset for package-only runs.
  The first Store submission must already be live before using this update workflow.
- Pre-create the `microsoft-store` environment. Require **bhagavan44** as the only reviewer,
  disable administrator bypass, restrict deployments to trusted release tags, and protect
  those tags against unauthorized creation and changes. If self-review is disabled,
  a different identity must publish the GitHub release so the owner can approve.
- Keep `AZURE_AD_TENANT_ID`, `SELLER_ID`, `AZURE_AD_APPLICATION_CLIENT_ID` and
  `AZURE_AD_APPLICATION_SECRET` exclusively in that environment. Never put them in the
  build job. The workflow needs read access to environment rules and deployment reviews.

## For each release

1. Before publication, read the current live four-part version in Partner Center and set
   `STORE_LIVE_VERSION` at repository level. This is a manual value. The verifier requires
   the candidate version to be strictly newer.
2. Review the release commit, bundle, SHA-256 and run attempt in the Actions summary.
   Recheck the live version and any pending submissions in Partner Center. Reject the
   deployment if the value is stale or the update is already pending.
3. In **Review deployments**, select **microsoft-store**, copy the exact confirmation
   from the summary into the review comment and approve. For example,
   `Submit v1.3.0 from 1.2.4.0 attempt 1`. This authorizes the Store upload.
   Missing rules, a bypass without a matching owner review, an API error or a different
   comment blocks submission before Store authentication.
4. Clear the variable for package-only runs or refresh it when the new version is live.
   For a retry, check Partner Center first, rerun all jobs and approve the new attempt.
   A submission-only rerun cannot reuse an earlier preparation or approval.
