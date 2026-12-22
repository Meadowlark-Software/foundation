# Services check the Azure database server's certificate

**Changed 2026-12-13.** The maintainer agreed to `VerifyFull`, for the services' connection string and the
administrator's, which the migration job uses and which had no SSL mode. The migration job connects before any service
is deployed, as the administrator and as the application role, so a certificate it cannot check stops the deploy and
leaves the services unchanged. The rest of this note is the choice before that, and the conditions still hold.

**Question.** `AddAzureServiceDatabase` gives services a connection string with `SSL Mode=Require`, which encrypts the
connection but accepts any server certificate, so whoever can intercept the traffic between a container app and the
flexible server could present their own. Should it use `SSL Mode=VerifyFull`, which also checks that the certificate
chains to a trusted root and names the host?

**Choice.** Keep `Require` until the maintainer agrees to change it. `VerifyFull` looks feasible on Azure Database for
PostgreSQL flexible server, with the conditions below; none of them has been tried against a real server here.

- The server's certificate names its host, `<server>.postgres.database.azure.com`, the name the connection string
  uses, also behind a private endpoint, whose DNS answers for the same name. So the host check holds as long as the
  connection string keeps the server's own name, never an IP address or a custom CNAME.
- Microsoft's guidance is to trust DigiCert Global Root G2 and Microsoft RSA Root Certificate Authority 2017, and
  DigiCert Global Root CA while the older certificates last, since the servers' certificates are moving from DigiCert to
  Microsoft's CA. Npgsql's `VerifyFull` checks the chain against the operating system's store unless `Root Certificate`
  names a file. The .NET container images carry the Mozilla bundle through `ca-certificates`; that it holds all three
  roots must be checked in the image a service actually runs, since a missing root fails every connection.
- Trusting the system store, rather than pinning a root with `Root Certificate`, keeps a rotation from breaking the
  services, as long as the image is rebuilt with current certificates. Microsoft warns that some clients fail under
  `verify-full` during a rotation because cross-signed intermediates create more than one path to a root; .NET's chain
  building tries other paths, but that is untested here.
- It changes only the published connection string. Under `aspire run` the local Postgres container has no TLS, and
  its connection string sets no SSL mode.
- The migration job connects with the connection string Aspire makes for the flexible server, whose SSL mode the
  packages do not set; the job's check that the application role signs in uses the job's SSL settings, so it would not
  prove `VerifyFull` works for the services unless the job's connection string uses it too.

**Reason.** A change that can stop every service from connecting should be tried on a real deployment first, by
someone who can roll it back, and the maintainer reviews and releases the packages.

**Revisit** if a deploy fails to check a certificate, such as when Azure moves its servers to another root.
