# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

## Security

1. **Sessions kept on the server.** An `ITicketStore` in `Persistence.Postgres`, so `AddCookieSignIn`'s cookie holds
   only a key, and ending a session, or every session of one person, takes effect on the server and not only in that
   browser. Today a copied cookie works until it times out.
