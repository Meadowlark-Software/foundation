# @meadowlark-software/schematics

Angular schematics that create the client of a repository made by `dotnet new meadowlark` and add a slice's page to it.

```bash
npx -p @angular/cli -p @meadowlark-software/schematics ng new angular-app \
    --collection @meadowlark-software/schematics --product Wren --slice Orders --item Order
cd angular-app
npm run api:types
npm run check
```

## New client

Run `ng new` once, from the repository's root, with the names given to `dotnet new`; `--skip-install` leaves the
install for later. Then `npm run api:types` generates the API's types from the repository's `openapi/` document.

The client uses `@meadowlark-software/angular` and `@meadowlark-software/angular-config`, with the tools they need
pinned. It has a shell that links to each slice's page, a sign-in page, the first slice's page with its tests, and
every text it shows in `messages/en.json`. `npm start` serves it beside the API under Aspire, and `npm run check`
lints, checks formatting, the messages and the API's types, tests and builds. Messages recompile as they change while
it serves; `npx meadowlark-messages templates` updates a component's messages after its template's change.

## Another slice

After `dotnet new meadowlark-slice` and `scripts/update-api.sh`, add the slice's page from `angular-app/`. It creates
the slice's folder under `src/app/`, adds its text to `messages/en.json`, and lists it in `src/app/slices.ts`, from
which the shell builds its routes and links.

```bash
npx ng generate slice --slice Invoices --item Invoice
```
