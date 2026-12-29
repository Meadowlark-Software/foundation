# The key stock stops when no active data protection key can be decrypted

**Question.** The key stock counted unexpired keys by their dates alone. A database copied from Azure to a server held
keys that Key Vault had encrypted, and the server's certificate could not decrypt them. The migration job reported that
it had stored 0 new keys and succeeded, and the site would have started with no key it could use. What should the job do
with keys that it cannot decrypt?

**Choice.** `Fill` decrypts every unexpired key. If some cannot be decrypted and no active key can be, it throws before it
stores a new key, so the migration job fails and the services do not start. The message names the two ways out: restore
what encrypted the keys, or delete them. If an active key can be decrypted, the others are logged as a warning and do not
count toward the year.

**Reason.** The alternatives were:

- **Store new keys and warn.** The site would start, but a mistyped certificate path or a mount that is missing looks the
  same as a move. The job would then sign everyone out and leave stored tokens unreadable, with only a warning.
- **Fail on any key that cannot be decrypted.** One old key would stop every deployment, although the service works.
- **Check when each service starts.** The services would fail one by one, after the deployment had replaced them. The job
  runs first, and Azure and Docker Compose both already stop on its failure.

The job now unwraps with the Key Vault key, as well as wrapping. The Key Vault Crypto User role, which the app host gives
it, allows both. A vault that cannot be reached also fails the job, as it already did when a new key was needed.

**Revisit** if ASP.NET offers a check of a key that does not create its encryptor, or if a way of encrypting keys charges
enough for each decryption to matter.
