# The app host puts the client's build in the API's image

**Question.** A service's API serves its Angular client from its own origin. When the app host publishes, something has
to build the client and put its files in the API's `wwwroot`; when it runs, the client's development server serves the
pages instead. The repository template did the first in the API's project file, with MSBuild targets that ran `npm ci`
and `npm run build` in `dotnet publish`; Factor and Quartermaster did it in their app hosts, with Aspire's
`PublishWithContainerFiles`. Which should Foundation provide?

**Choice.** `WithClient(name, appDirectory, buildDirectory)` in `Meadowlark.Foundation.AppHost`, which references
`Aspire.Hosting.JavaScript` for it. When the app host runs, it starts the development server; when the app host
publishes, it builds the client in a Node.js image and copies its build into the API's image as `wwwroot`. The
template's MSBuild targets are gone.

The alternative was to ship the MSBuild targets in a package's build files and have the app host only start the
development server. That builds the client on whatever machine publishes, with its Node.js, and makes `dotnet publish`
need npm; and the two apps would still keep their own app host code.

**Reason.** Both apps already publish through Aspire and build their images with it, so the image is the one place the
client must be, for Azure Container Apps and Docker Compose alike. Aspire builds the client in a container from the
client's own `.nvmrc`, so a publish gives the same build on any machine, and one call says both what runs locally and
what is published, in the app host, which already decides that.

**Revisit** if a service publishes the API other than through Aspire's images, such as `dotnet publish` to an App
Service, or if Aspire's JavaScript integration changes how it builds a client's image.
