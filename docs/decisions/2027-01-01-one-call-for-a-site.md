# One call publishes an app as a site on the server

**Question.** Finch, Factor, and Quartermaster each called the same six methods, in the same order, to publish to the
shared server, and each test project had its own code to publish the app host and read the Compose file. A new repository
had neither, so it could not be deployed. What should a package offer, and what should stay in the app?

**Options.**

1. **Leave the methods separate, and put the calls in the template.** Each app still holds a copy, which an update of the
   package does not reach.
2. **One method with options** for memory limits, jobs, and certificates. It would repeat the methods that already set those
   on a service, and each new need would be another option.
3. **One method for what every site has**, and the existing methods for what differs.

**Choice.** Option 3, `AddComposeSite`. It takes the site's name, the service that visitors reach, and the host name's
parameter if the app uses it elsewhere, as Factor does. It returns the Compose environment, so an app can change anything
more. Memory limits stay on each service, because only the app knows what a service needs, and the pack step refuses one
without a limit, so none is forgotten.

`PublishedComposeFile` gives each service's text, not a parsed service. The tests look for text, such as a secret's
placeholder, wherever it is in a service, and a parsed service would need a type that follows each version of Aspire.

**Checked** by moving copies of the three apps, and the groceries app in `experiments/`, to `AddComposeSite`. Each
published the same Compose file as before, byte for byte.

**Revisit** if a site needs more than one service that visitors reach, or if apps are deployed in another way.
