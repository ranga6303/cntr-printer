# Phase 1 architecture

The WPF dashboard references the printing library directly. Both test
projects reference the same library. The library has no UI dependency.

## Planned flow

1. Discover printers and require explicit selection.
2. Validate PrintCommand and prepare the PDF.
3. Submit once and return a SubmissionResult.
4. Observe the queue by printer and job ID. Preserve confirmed terminal
   outcomes across disappearance. See [AGENTS.md](../AGENTS.md).

## Open decisions

Define the rendering boundary, observation lifetime and cancellation evidence.
