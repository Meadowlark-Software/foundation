<!-- Temporary copy of documents/agents/commits.md (commit 19d3c4b, 2026-12-07), until the sync script exists. Edit it there, not here. -->

# Commits and pull requests

Read before committing, pushing, or opening or merging a pull request (`AGENTS.md` 18).

1. **A commit's subject, and a pull request's title, is an imperative sentence, starting with a capital, that says what
   changed for someone using the project.**
   The body is plain prose saying what was wrong or missing and what is true now, wrapped at about 72 characters.

2. **One change per pull request.**
   Commits inside it may be split to ease review, since a squash merge folds them into one. A file move or a large
   regeneration gets its own pull request, or is a reason not to squash (rule 5).

3. **Work on a branch and merge through a pull request; never push a branch or tag, merge, or publish without the
   maintainer's go-ahead.**
   In an empty repository, the first commit is an empty root commit on the default branch, so pull requests have a
   base.

4. **A pull request says what changed and why, that the finish commands passed, and what was not checked.**
   When squashing, the commit message is the title and a prose body per rule 1, not the description's checklists.

5. **Merge a pull request by squashing it, unless its commits must stay separate on the default branch; say why in the
   pull request.**
   Commits that are merely easier to read apart are not a reason.
   **Why.** The default branch then has one commit per change, each with a reviewed message, that reverts cleanly.
