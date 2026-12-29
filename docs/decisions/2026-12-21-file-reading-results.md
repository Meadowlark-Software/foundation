# Reading a handwritten file returns what is wrong with it

**Question.** `FileFormat.Parse` threw `InvalidDataException` for a mistake in the file. A person writes these files, so
a mistake is expected, and the shared rules want expected failures returned. But most of Owl's files ship with it, and
there a mistake is a bug. What should `Parse` return, and what should such a caller do?

**Choice.** `Parse` returns a closed record, `FileReading<T>`, that is either `Read` or `Refused`. A refusal has the
whole message, which names the file and lists every problem. `OrThrow` gives the value or throws that message.

A list of problems on the refusal, with the source and format beside it, was the alternative to one message. No caller
does anything with a problem but show it, and a file that is not JSON has no list. A second method, `ParseOrThrow`, was
the alternative to `OrThrow`; every implementation of `IFileFormat<T>` would have to repeat it.

`FormatPolicy.EnsureSupported` still throws. It is for files a program writes, where an unknown version means the wrong
build is reading them, and `IsSupported` answers without throwing.

**Reason.** The compiler now makes a caller that shows a file's mistakes handle them, and one that cannot continue says
so where it calls.

**Revisit** when a caller needs the problems one at a time, such as an editor that marks each in its place.
