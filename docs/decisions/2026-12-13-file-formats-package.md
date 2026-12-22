# Files a person writes are read by a package apart from Platform

**Question.** `Hosting` and `Platform` each had a large part about configuration: `Hosting` reads a service's settings,
and `Platform` read JSON files a person writes, with `ConfigFormat`. Should they be one, or be divided another way?

**Choice.** `ConfigFormat` and what it uses move to `Meadowlark.Foundation.FileFormats`, which references nothing, and
are named for files: `FileFormat`, `FileProblems`, `FileWord`. `Hosting` is unchanged.

The alternatives were to join both in one configuration package; to move the settings out of `Hosting` as well; and to
change only the namespace, leaving the code in `Platform`.

**Reason.** The two only look alike. Settings are a section of .NET configuration, layered from files, the environment,
and the command line, and a mistake stops the host. A file format is one versioned document, and a mistake makes only
that file invalid. They share no code, and no repository uses both.

`Platform` abstracts the file system, the environment, and the console. The formats were nearly half its code and used
none of it, and most repositories that take `Platform` read no such files. Where they are used, they read maps, rule
sets, and recordings more than configuration, so the old name misled.

`Hosting` is nearly all settings already, and moving them would leave the person's key and the API document build check
without a home, as the decision on the Jobs package found.

**Revisit** if a repository needs a service's settings and a file format checked by the same rules.
