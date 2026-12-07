# @meadowlark-software/schematics

Makes the Angular client of a repository made by `dotnet new meadowlark`, with the shared settings, its first slice's
page and the finish commands in place. Run it once, from the repository's root, with the names given to `dotnet new`:

```bash
npx -p @angular/cli -p @meadowlark-software/schematics ng new angular-app --collection @meadowlark-software/schematics --product Wren --slice Orders --item Order
```

It writes `angular-app/` and installs its packages (`--skip-install` leaves that for later). Then generate the API's
types from the repository's `openapi/` document, and check everything:

```bash
cd angular-app
npm run api:types
npm run check
```

The client has:

- `@meadowlark-software/angular` and `@meadowlark-software/angular-config`, with the tools they need pinned to the
  versions this release was tested with: Angular, ESLint, Prettier, Vitest with jsdom, Testing Library, axe and
  Paraglide.
- A shell that links to each slice's page, listed in `src/app/slices.ts`, applies the stored theme first and names each
  tab; a reload after a deploy; and the session, with a sign-in guard and a sign-in page: a button that signs in through the API's OpenID Connect
  provider and comes back, or, when the API signs in by name, as it does in development with no provider, a form for
  the name.
- The first slice's page, `src/app/orders/`: it lists the signed-in person's items through `orders-client.service.ts`,
  typed from the API's document, and writes one through a signal form that shows the API's codes on the field. Its
  tests answer the requests as the API does and check the page with axe.
- Every word it shows in `messages/en.json`, compiled by Paraglide into `src/paraglide/`.
- `npm start`, which serves it on the port Aspire gives it and sends `/api`, and the provider's answer at `/signin-oidc`, on to the API, and `npm run check`, which
  lints, checks formatting and the API's types, tests and builds.

## Another slice

After `dotnet new meadowlark-slice` and `scripts/update-api.sh`, add the slice's page from `angular-app/`:

```bash
npx ng generate slice --slice Invoices --item Invoice
```

It writes `src/app/invoices/`, like the first slice's folder, adds the page's words to `messages/en.json`, and adds the
page to `src/app/slices.ts`, from which the shell makes its routes and its links.
