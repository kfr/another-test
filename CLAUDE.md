<!-- factory: template, fill in before merging -->
# another-test

What this repository is, who owns it, and what an agent must know before it changes anything.

## Commands

```bash
dotnet build AnotherTest.slnx
dotnet test AnotherTest.slnx --no-build
dotnet format AnotherTest.slnx --verify-no-changes --no-restore
```

These are the checks in `.factory/checks.json`. The factory runs them on every agent branch before it opens a PR.

## Rules

- Write the rules the agent works by and the reviews judge by: architecture, naming, tests, what never to touch.
- Remove the first line of this file when it is done. Until then the onboarding check reports it as not ready.
