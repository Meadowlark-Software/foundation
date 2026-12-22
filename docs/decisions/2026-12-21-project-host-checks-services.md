# ProjectHost checks a host's services in a container of its own

**Question.** .NET checks that a container can make its services only in Development, so a missing registration passes
every test and fails on a server. Factor and Finch each build their hosts again in a test to check it, with settings
kept by hand. `ProjectHost` already builds each host as it is deployed. How should it check the services?

**Choice.**

- The generic host announces that it is building before it does, which gives `ProjectHost` the registrations. Once the
  host is built, it builds a second container from them with `ValidateOnBuild` and `ValidateScopes`, which makes no
  service.
- It always checks, with no option to turn it off: a host that fails it fails in Development too.

Turning the two options on in the host's own container was the alternative. It replaces whatever the host set, and a
test that resolves a scoped service from the built host would start to fail.

**Reason.** The host a test is given is then the one that is deployed, and the failure names every such service at once.

**Revisit** if a host uses a container other than .NET's, whose registrations the collection does not hold.
