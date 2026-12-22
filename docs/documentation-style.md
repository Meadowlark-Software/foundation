# Documentation style

How this repository's text is written: a package's XML docs, messages, `README.md`, and `<Description>`, and the code
comments and documents around them. It follows Microsoft's conventions for .NET, so a consumer reads the same kind of
text for Foundation types as for the BCL's. `csharp 21` still binds: `<summary>` says what, and `<remarks>` says why
the code is not obvious.

## All text

- Write short, plain sentences in the present tense. Say what a consumer needs to use the API correctly; leave out how
  it is implemented, how it came to be, and why Meadowlark wants it.
- Keep every caveat that changes how a consumer calls the API: a default, a limit, an exception, a thread-safety or
  ordering guarantee.
- Name each thing once, by its type or member, rather than describing it.
- Use the active voice, and address the reader as "you" or with an imperative. Reference text, such as XML docs and
  messages, does neither: it describes the member or the failure.
- Put the main point first. Split a sentence that needs more than one "which", "so", or "because".
- Use one term for one thing, and the term .NET uses where it has one.
- Write American English, with a comma before the "and" or "or" of a list of three or more, sentence-style
  capitalization in headings, and no contractions.

## XML docs

| Element | Summary starts with | Example |
| --- | --- | --- |
| Class or record | `Represents` or `Provides` | `Represents the outcome of one job pass.` |
| Static class | `Provides` | `Provides extension methods that register the job services.` |
| Interface | `Defines` or `Provides` | `Provides access to the process's environment.` |
| Enum | `Specifies` | `Specifies why a process is not running a job.` |
| Enum member | What the value means | `Another process holds the job.` |
| Constructor | `Initializes a new instance of the <see cref="T"/> class.` | |
| Method | A third-person verb | `Reads the file as UTF-8 text.` |
| Get-only or `init` property | `Gets` | `Gets the job's name.` |
| Settable property | `Gets or sets` | `Gets or sets the delay before the first pass.` |
| `bool` property | `Gets a value indicating whether` | `Gets a value indicating whether a pass is running.` |
| Event | `Occurs when` | `Occurs when a pass finishes.` |

- A default follows in the summary as its own sentence: `The default is 30 seconds.`
- Every type parameter, parameter, and non-`void` return has `<typeparam>`, `<param>`, and `<returns>`. A parameter's
  text is a noun phrase: `<param name="path">The path of the file to read.</param>`.
- A `bool` return reads `<see langword="true"/> if …; otherwise, <see langword="false"/>.`
- A task's return describes its result: `<returns>A task whose result is the file's text.</returns>`. A `Task` or
  `ValueTask` with no result: `<returns>A task that represents the asynchronous operation.</returns>`.
- `<param name="cancellationToken">The token to monitor for cancellation requests.</param>`.
- Each exception a caller can be expected to handle or avoid has `<exception cref="…">` saying when it is thrown,
  starting with the condition: `<paramref name="path"/> does not exist.`
- Write `<see langword="null"/>`, `true`, `false`, `static` and other keywords as `<see langword="…"/>`; refer to
  parameters with `<paramref name="…"/>`, type parameters with `<typeparamref name="…"/>`, and other code with
  `<see cref="…"/>`, or `<c>…</c>` when it cannot be referenced.
- An implementation of a documented interface member uses `<inheritdoc/>` unless it adds something.

## Exception and log messages

- An exception message is one or more complete sentences, each ending in a period. The first says what is wrong, naming
  the actual and expected values. A second, if the reader can act, says how to fix it with an imperative.
- Leave out why the rule exists and what would have happened without the check, unless the reader needs it to choose
  the fix.
- Put a value taken from input in single quotes: `'orders' is not a registered job.`
- A log message is one or more complete sentences that state what happened, each ending in a period, with values as
  named placeholders.

## Code comments

- A comment gives only what the code cannot say, in as few complete sentences as that takes, starting with a capital
  and ending in a period.

## TSDoc

The npm packages follow TypeScript's conventions instead of .NET's, with the same tone.

- The summary is the first sentence. A function or method starts with a third-person verb, a class or interface with
  `Represents` or `Provides`, a property with a noun phrase, and a `boolean` property with `Whether`.
- Every parameter has `@param name - …`, every non-`void` return has `@returns`, a thrown error has `@throws`, and a
  default has `@defaultValue`. Why-notes go in `@remarks`.
- Refer to symbols with `{@link …}` and to other code with backticks.

## README

A README helps a consumer choose the package and start using it. The XML docs or TSDoc are the reference.

- Start with one sentence saying what the package is for, then a code block that registers it in a typical host.
- Give each feature a section of one to three sentences saying what it does and when to use it, then a short code
  sample of the common case. Name the types and members to look up rather than describing them.
- Leave out defaults, limits, configuration keys, exceptions, startup failures, log levels, meters and extension points.
  Each belongs in the docs of the member it applies to; before you remove one from a README, make sure it is there.
- Name a configuration section and the settings type that documents its keys: `AddWebDefaults` binds `RateLimits` to
  `RateLimitSettings`.
- Point to another package in one sentence naming the member to use there.
- Aim for under 120 lines; a package with many features may need more, but no section needs more than a short
  paragraph and a sample.

## Description

- One sentence, under 200 characters, ending in a period, saying what the package provides. nuget.org shows it in search
  results.
