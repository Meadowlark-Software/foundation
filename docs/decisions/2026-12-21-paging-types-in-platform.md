# The paging types are in Platform, and their HTTP answer is in Web

**Question.** `Page<T>`, `PageRequest` and `OkOrBadCursor` were in `Persistence.Postgres`, beside `ToPageAsync`. A
slice's services and endpoints reference no persistence package, so neither could name a page, and the template's notes
were a list cut off at 100. Where do they belong?

**Choice.**

- `Page<T>` and `PageRequest` are in `Platform`, which depends on nothing. A slice's services project references it.
- `OkOrBadCursor` is in `Web`, beside `Problems`, which it had copied a constant from.
- `ToPageAsync` and `KeysetOrder` stay in `Persistence.Postgres`.

A package of its own for the two records was the alternative: one more package for every service to add, for two types
that `Web` and `Persistence.Postgres` would both reference.

**Reason.** Each layer names a page with a package it may already reference, and a service can be tested with a page and
no database.

**Revisit** if paging grows past the two records, such as with a second way to page.
