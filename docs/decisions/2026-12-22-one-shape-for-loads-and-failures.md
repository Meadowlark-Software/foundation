# Loads have one state, and failures one table of words

**Question.** The Angular library had four types for the state of a load, and two ways to word a failure: a function for
actions and a table for pages. An action that no one had worded failed without a message. Factor wrapped the table to add
the words that every page shares. How should an app show a load, an action, and a form's failure?

**Choice.**

- `LoadState` is the state of every load. A debounced request adds `idle`, and a paged load is ready with its rows once the
  first page arrives. `PageLoadState` is a page's view of it.
- A failure is worded by a table with one function for each reason. A page's or an action's own table comes before the
  app's for the same reason, and its `failed` comes after the app's words for a more specific one.
- Creating an action or a page's load that could fail without words throws an error, unless the action has `onFailed`.

Falling back to an English sentence of the library's own was the alternative to throwing. The library shows no text of its
own, because it cannot know the app's language.

**Reason.** The order lets a page say what could not be loaded while the app says, once, what a rate limit or a missing
role means. An error at creation appears the first time a page is opened, and a missing message only when a server fails.

**Revisit** if a page needs its own `failed` to replace the app's words for a specific reason; it can give that reason
itself today.
