# The file system has two halves

**Question.** Owl kept an `IFileSystem` of its own, because its shape differs from `Platform`'s and most of its code uses
it. What should one interface that serves every repository look like?

**Choice.** Owl's shape: `IFileSystem` holds `Files` and `Directories`, each with its own interface. Only `IFileSystem` is
registered. Where the two behaved differently:

- A listing throws when the directory is missing, returns full paths, and includes hidden entries.
- The last write time is a `DateTimeOffset`, and a missing file throws.
- Deleting a file whose directory is missing does nothing.
- A file can be read while it is written.

The directory for temporary files stays on `IEnvironment`.

The alternatives were to keep one flat interface, with the whole-file reads and writes as extension methods; to register
each half, so a class could take only one; and to split reading from writing.

**Reason.** The halves group the members by what they act on and let their names be short. In Owl no class takes one half
alone, and many use both, so registering them would add a choice without a use. Splitting reading from writing would ask
every constructor to choose, to prevent a mistake no repository has reported. An empty listing for a missing directory hides a
mistyped path, and a listing that leaves out hidden entries does so without a word.

**Revisit** if a class needs to be held to one half, or to reading only.
