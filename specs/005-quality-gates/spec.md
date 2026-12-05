# Evidence-backed quality gates

## User story

As a maintainer, I want every proposed change checked against the engineering metrics used by Monstertacle so that a green build includes evidence about maintainability, tested behavior and architectural boundaries.

## Acceptance

1. A checkout can restore pinned tools and run the same guards as CI, against an explicit Git base.
2. Exceeding any configured limit, skipping a source file, accepting stale mutation data or losing compiler context fails qualification.
3. Reports include structural metrics, five SOLID analyses, dependencies, cohesion, duplication, coverage by branch, line, type, member and diff, CRAP and mutation outcomes.
4. New or changed SOLID review evidence requires an explicit, source-bound decision. Compiler-bound dependency violations fail the native D guard.
5. Two independent reviewers examine runtime safety and the integrity of the metrics, reproduce failures where possible, and verify corrections.
6. Native Linux and Windows runs produce inspectable evidence and distribution archives. Secret scanning remains mandatory.
