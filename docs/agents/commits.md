<!-- Temporary copy of documents/agents/commits.md (branch plan-shared-agent-instructions, 2026-12-03), until the sync script exists. Edit it there, not here. -->

# Commits and pull requests

Read before committing, pushing or opening a pull request (`AGENTS.md` 18).

1. **A commit's subject is an imperative sentence, starting with a capital, that says what changed for someone using the
   project.**
   The body is plain prose saying what was wrong or missing and what is true now, wrapped at about 72 characters.

2. **One change per commit.**
   Generated output, formatting-only changes and file moves each get their own commit.

3. **Work on a branch and merge through a pull request; never push a branch or tag, merge, or publish without the
   maintainer's go-ahead.**
   In an empty repository, the first commit is an empty root commit on the default branch, so pull requests have a
   base.

4. **A pull request says what changed and why, that the finish commands passed, and what was not checked.**
