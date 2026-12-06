# Releases go out in batches, from one tag

**Question.** Each package had its own tag, `<PackageId>/v<Version>`, and each tag started its own run of the release
workflow, which built and tested the whole repository and waited for its own approval. A round of ten releases took ten
builds and ten approvals, and GitHub starts no workflow for a push of more than three tags. How should several packages
be released at once?

**Choice.** One tag, `release/<name>`, on a commit of `main`, starts one run of `release.yml`. Its jobs ask nuget.org
and npmjs.com which package versions they lack, build and test once, pack only those, and publish them all after one
approval of the `release` environment. NuGet and npm share the one workflow file, which both registries' Trusted
Publishing names.

The alternatives were keeping a tag per package and approving the waiting runs in bulk from the command line, which
still costs one build per package and keeps the three-tag limit, or listing the packages to release in the tag or a
file, which can disagree with the versions in the projects.

**Reason.** The registries already know what is released, so asking them needs no list to keep and cannot release a
version twice; a rerun skips what an earlier attempt published. One run builds and tests the commit once, and one
approval reviews the batch as a whole. A package and the packages it depends on are released together, so nothing waits
on another release's validation.

**Revisit** if a package needs releasing apart from the rest on a commit where others have unreleased versions, which
this cannot do; or if a registry without Trusted Publishing is added, since one workflow file then holds a stored key
for every package.
