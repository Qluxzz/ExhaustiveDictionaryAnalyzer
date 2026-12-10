# How to release

Publishing is automatic. Publishing a GitHub release runs `.github/workflows/publish.yml`, which
runs the CI workflow, packs `ExhaustiveDictionary.Package` with the release's tag as the version,
and pushes the package to nuget.org.

1. Make sure `main` is green.
2. If `ExhaustiveDictionary/AnalyzerReleases.Unshipped.md` lists any rules, move them into
   `ExhaustiveDictionary/AnalyzerReleases.Shipped.md` (see below) and merge that to `main`.
3. Create a GitHub release with a tag that is the version, such as `v2.0.1` or `v2.0.1-beta.1`.
4. Publish the release.

The tag is the version that ships, so there is nothing to bump by hand. A local pack has no
version of its own; pass one, such as
`dotnet pack ExhaustiveDictionary.Package -c Release -o artifacts -p:Version=2.0.1`.

The push uses nuget.org trusted publishing (`NuGet/login`), so no API key is stored in the
repository. One-time setup on nuget.org: add a trusted publishing policy for the GitHub repository
`Qluxzz/ExhaustiveDictionaryAnalyzer` and the workflow file `publish.yml`, with the environment
left empty because the publish job does not declare one.

## Analyzer release tracking

`ExhaustiveDictionary/AnalyzerReleases.Shipped.md` and `AnalyzerReleases.Unshipped.md` list every
diagnostic rule with its category and severity. The build fails (RS2000–RS2008) when a rule in the
code is missing from them or differs from them, so adding a rule or changing a rule's severity or
category while developing means adding the line the error suggests to `Unshipped.md`.

When releasing a version whose `Unshipped.md` lists rules, move those lines into `Shipped.md` under a
heading for the version you're about to tag, and leave `Unshipped.md` with only its table header:

```md
## Release 2.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EXHAUSTIVEDICT0004 | Usage | Warning | EnumDictionaryAnalyzer
```

Rules whose severity or category changed go under `### Changed Rules`, and removed rules under
`### Removed Rules`. When no rules changed, `Unshipped.md` is already empty and there is nothing to do.

`publish.yml` refuses to publish while `Unshipped.md` lists any rules. Nothing checks that the
`## Release` heading matches the tag, so check that by hand.
