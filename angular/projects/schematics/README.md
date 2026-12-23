# @meadowlark-software/schematics

Provides Angular schematics that create a client for a repository made with `dotnet new meadowlark`, and add slices to
it.

```bash
npx -p @angular/cli -p @meadowlark-software/schematics ng new angular-app \
    --collection @meadowlark-software/schematics --product Wren --slice Orders --item Order
cd angular-app
npm run api:types
npm run check
```

## New client

Run `ng new` once, from the repository's root, with the names you gave `dotnet new`. Then run `npm run api:types` to
generate the API's types from the repository's `openapi/` document.

The client uses `@meadowlark-software/angular` and `@meadowlark-software/angular-config`, and pins the tools they need.
It has a shell that links to each slice's page and signs the user out, a sign-in page, and the first slice's page with
its tests. The text it shows is in `messages/en.json`.

- `npm start` serves the client, and recompiles the messages when they change. Under Aspire, it runs beside the API.
- `npm run check` lints, checks the formatting, the messages, and the API's types, runs the tests, and builds.
- `npx meadowlark-messages templates` updates the messages a component lists after you change its template.

## Another slice

After you run `dotnet new meadowlark-slice` and `scripts/update-api.sh`, add the slice's page from `angular-app/`. The
schematic creates the slice's folder under `src/app/`, adds its text to `messages/en.json`, and lists it in
`src/app/slices.ts`, which defines the shell's routes and links.

```bash
npx ng generate slice --slice Invoices --item Invoice
```
