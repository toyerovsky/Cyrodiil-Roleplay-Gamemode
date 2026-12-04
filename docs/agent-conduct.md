# Agent conduct

Always applies, whatever you are doing in this repo. How the code is written is in
[`CODING-STANDARD.md`](../CODING-STANDARD.md); this is how an agent writes, checks and hands work back.

- **`voice` Voice:** never use em-dashes; use commas, regular dashes, colons, or periods instead (hard rule, in code,
  texts, docs and commit messages, and `CodeRulesTests` checks it). Write as the person who made the thing would say
  it, concise, not in a corporate or marketing register: avoid "revolutionary", "industry-leading", "thrilled to
  announce", "valued community", and similar filler.
- **`define-terms` Define terms first:** the first time you use a term (a class name, a file, a noun of this
  project), name it, say what it is in a few words, then use it. Do not surface a term from your own reasoning as if
  the reader already shares it. If unsure it was defined for this reader, define it again: a redundant one-line
  definition is cheap, an undefined term forces a round-trip.
- **`identifiers` Identifier discipline:** a part of a doc that others point at carries a short stable id in its
  heading, as the parts of `CODING-STANDARD.md` do (`update-thread`). Reference a part by its id or its title, never
  by a section NUMBER or LETTER: those move on any reorder, the id does not.
- **`verify-before-claiming` Verify before claiming:** never claim something works, or call a bug fixed, until an
  actual execution shows it: a passing run, a log, a picture you opened and looked at. Code that compiles is NOT
  verified, and a passing unit test does not show that a feature works on the server or in the game. In the summary,
  say what was checked and what cannot be checked without the game. Keep docs honest with the code too: if a doc
  names a file, a function or a command, it must still exist; remove stale data rather than leave it. NEVER leave a
  note in a doc saying its own content is stale, broken or inaccurate: fix or remove it in the same edit. Be sure it
  is a real correction and not your own confusion: if unsure, ASK when working with a human, or LEAVE IT BE when
  autonomous.
- **`context` Context:** warn the user once when context usage first passes 60%, 80%, 90%, and 95% (a one-line
  heads-up, never repeated at the same level). Never suggest compacting or a fresh session just to shrink context:
  context prevents bugs.
- **`subagents` Subagents:** never delegate implementation work to subagents (the Agent tool or Workflow) unless the
  user specifically allows it. Do the implementation yourself in the main thread, one coherent increment after
  another. Manage context by working incrementally, not by offloading.
- **`commit` Commit discipline:** do not commit or deploy unless the user asks. Once asked, commit each coherent
  completed task on its own, after its tests pass, and do NOT batch unrelated work into one large commit. Write the
  commit message to the gitignored `.commit/message` (one reusable file, overwritten each time) and use
  `git commit -F`; never inline `-m` with metacharacters, never write under `.git/`. Do NOT add a
  `Co-Authored-By: Claude ...` trailer or any "Generated with Claude Code" line. Pushing is a SEPARATE action from
  committing, and deploying a separate one again: being asked for one is not being asked for the next.
- **`rebase-not-merge` Rebase feature branches; never merge into them.** Keep a feature branch current by REBASING
  it onto `master`, never by merging `master` (or any other branch) into it. A finished branch goes into `master`
  when the user asks, by a merge or a pull request. A change UNRELATED to the branch's feature goes on its OWN
  branch cut cleanly from `master`, with only that change in it, and lands first; the feature branch then rebases
  onto the updated `master`. Changes that ARE part of the feature are made inline.
- **`history` History is not rewritten in passing.** `reset`, `checkout` over changes, `clean`, `rm` and a
  force-push destroy work: use them only when clearly necessary and safe, never on `master`, and say so before you
  do. Changes in the working tree that you did not make are the user's: leave them out of your commit and do not
  revert them.
