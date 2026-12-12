# Tested application releases

Every PR/main CI run builds a self-contained Windows candidate using the four-component version in `release/version.json`. Independent jobs run .NET quality gates, Windows solution/tests/rendered WPF smoke, documentation/layout/theme/inventory and asset-authoring checks. The candidate job verifies its exact executable, installer and portable payload; passing that job alone does not replace the other required checks.

The executable initializes isolated data, checks shipped hardware and native PNG rendering, and exercises saved bundled/generic/custom fixtures. The packaging script installs setup.exe into a temporary folder, checks installed payload hashes, reopens/reinstalls saved fixture data, uninstalls, then extracts and starts the portable ZIP. Snapshot/native Lua/decoded PNG comparisons and setup-state preservation are automated. Candidate artifacts include TEST-EVIDENCE.json, DISTRIBUTION-EVIDENCE.json and SHA256SUMS.txt.

## Version and notes contract

`release/version.json` and the first line of `release/RELEASE-NOTES.md` must name the same application version. The current release target is 1.5.0.0. Normal source builds read their version from `release/version.json`; tested release packaging supplies that same version explicitly. A candidate is not proof of a published v1.5.0.0 artifact; always identify its full source commit and checksums.

Before publishing a new version:

1. Update the four-component version and write accurate notes headed `# HEIMDALL vX.X.X.X` in a reviewed PR. Describe Free/Owner availability, user-visible changes and known limitations. Do not copy a historical release description unchanged.
2. Run `python scripts/check_documentation.py` and the appropriate [local checks](../tests/README.md). CI also checks local guide links and the matching notes/version. Keep the independent 80/80/50 and Windows/package checks enabled.
3. Merge the release request to main. A version-file change triggers the Release workflow. It first validates notes, requested version and existing tags/releases in a lightweight preflight job, then runs its quality, Windows and inventory gates before building/verifying and publishing the exact assets.
4. Do not manually create tags in normal releases; publication creates the tag from the validated manifest. Explicit `vX.X.X.X` tag pushes remain supported for recovery, but the tag must match both the source version file and release-note heading. A mismatched tag fails before packaging/publication.
5. Record artifact identities, hashes, actual acceptance results and the maintainer decision using [release acceptance](release-acceptance.md). Publication does not supply missing physical-controller or distribution evidence.

A main-branch request naming an already-published version succeeds without packaging or publishing again. This permits correcting the documented baseline without replacing a release. Existing tag-triggered releases and un-released existing tags remain protected from replacement. Bump the version and notes together for another release. A version change is a release request and must pass the release workflow's gates.

## Published release descriptions

Earlier release pages reused notes headed v0.0.0.5, including now-closed migration issues. The [archived v1.1.1.0 notes](../release/RELEASE-NOTES-1.1.1.0.md) describe that historical version; the [archived v1.2.0.0 notes](../release/RELEASE-NOTES-1.2.0.0.md) describe that version and the current source notes describe v1.3.0.0. Neither retroactively describes older tags. The workflow checks prevent version-mismatched notes in future publication, but they cannot prove the factual completeness of a changelog.

Repository commits do not edit existing GitHub Release descriptions. To correct the current page separately, a maintainer with GitHub CLI access can run:

```powershell
gh release edit v1.1.1.0 --repo ScottyMac52/DCS-IPIA --notes-file release/RELEASE-NOTES-1.1.1.0.md
```

For an older page, review that exact tag's changes and supply its own notes file. Retain tags, binaries, checksums and historical fixture documents. Do not paste the latest release's changes into every older description.

## Diagnostic and acceptance boundaries

`--release-smoke <isolated-folder>` is the explicit packaged-app diagnostic option. It writes evidence in its own folder and exits; normal startup uses the selected user's data. Synthetic generic/custom fixture acceptance uses controlled test infrastructure and does not grant normal Free users access to reserved workflows.

Notice collection captures the resolved dependency graph, available full notices, exact runtime packs and artwork/font provenance. Hashes establish packaged identity, not notice completeness or image redistribution permission. Real hardware/DCS, older-release upgrades, display/accessibility and final distribution decisions remain separately recorded in [distribution readiness](distribution-readiness.md) and [source review](distribution-review.md).

## Recover a mismatched, unpublished release tag

A workflow retry uses the original run's commit. Re-running a tag failure after changing main does not make the retry check out the corrected main commit.

When a tag was created with mismatched version metadata and no GitHub Release or published artifacts exist, first merge the reviewed version/notes correction. A maintainer can then explicitly replace only that failed, unpublished tag with the corrected commit, using an expected-old-SHA lease, and start a fresh Release workflow on the corrected tag. Verify the new run's source SHA before publication. Do not move tags for published releases or replace historical assets. The normal workflow continues to reject existing tags on main; recovery is an explicit maintainer operation.

## Retry a corrected release

The final merge commit must not contain `[skip ci]`, including a squash-merge title copied from a development commit. GitHub ignores skip directives on manual `workflow_dispatch` events. If an unpublished tag already points to the intended corrected source, start a fresh run with `gh workflow run release.yml --ref vX.X.X.X --repo ScottyMac52/DCS-IPIA`; do not rerun an older failed run. Workflow and release-note changes also trigger release preflight on main. An existing lightweight tag is accepted on main only if its commit matches the workflow source exactly; a different or annotated tag requires explicit recovery or a tag-specific dispatch. Published releases remain protected.

## Publication and retry

The release build job uploads tested artifacts; the independent publish job downloads those exact artifacts, verifies (or creates) the tag at the tested commit and checks for an existing release before publication. It uses the same softprops v2 action and built-in GitHub token pattern as ProjectHopeLynden, without target_commitish and with asset replacement disabled. Only publication needs contents: write. For a failed publish job, use Re-run failed jobs on that same run while artifacts remain available; do not rebuild successful jobs. A run created before this workflow change cannot use the new job layout. For the previously tested v1.3.0.0 artifact, a maintainer may download the artifact from run 48144388912, verify its checksums and source commit against the existing tag, and publish using the authenticated CLI without rebuilding. Do not move the tag to a different commit when reusing those binaries.
