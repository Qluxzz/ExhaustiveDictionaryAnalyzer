# How to release

Publishing is automatic. Publishing a GitHub release runs `.github/workflows/publish.yml`, which
runs the CI workflow, packs `ExhaustiveDictionary.Package` with the release's tag as the version,
and pushes the package to nuget.org.

1. Make sure `main` is green.
2. Create a GitHub release with a tag that is the version, such as `v2.0.1` or `v2.0.1-beta.1`.
3. Publish the release.

The tag is the version that ships, so there is nothing to bump by hand. A local pack has no
version of its own; pass one, such as
`dotnet pack ExhaustiveDictionary.Package -c Release -o artifacts -p:Version=2.0.1`.

The push uses nuget.org trusted publishing (`NuGet/login`), so no API key is stored in the
repository. One-time setup on nuget.org: add a trusted publishing policy for the GitHub repository
`Qluxzz/ExhaustiveDictionaryAnalyzer` and the workflow file `publish.yml`, with the environment
left empty because the publish job does not declare one.
