# Proposal: Adjust Polling Interval

## Summary

Change the import status polling interval from 5 seconds to 15 seconds and adjust max iterations from 60 to 20, maintaining the ~5 minute timeout while reducing unnecessary API calls.

## Current State

**File:** `Presentation/UploadProgressModel.cs`

```csharp
for (int i = 0; i < 60; i++)
{
    await Task.Delay(5000);
    var status = await _graphService.CheckImportStatusAsync(importId);
    // ...
}
```

- **Interval:** 5 seconds
- **Iterations:** 60
- **Total timeout:** ~5 minutes
- **API calls:** Up to 60 status checks per upload

## Proposed Change

```csharp
for (int i = 0; i < 20; i++)
{
    await Task.Delay(15000);
    var status = await _graphService.CheckImportStatusAsync(importId);
    // ...
}
```

- **Interval:** 15 seconds
- **Iterations:** 20
- **Total timeout:** ~5 minutes (unchanged)
- **API calls:** Up to 20 status checks per upload (67% reduction)

## Implementation Details

### Modify: Presentation/UploadProgressModel.cs

Change two values:
- `Task.Delay(5000)` → `Task.Delay(15000)`
- `i < 60` → `i < 20`

Optionally extract as constants:
```csharp
private const int PollIntervalMs = 15_000;
private const int MaxPollIterations = 20;

for (int i = 0; i < MaxPollIterations; i++)
{
    await Task.Delay(PollIntervalMs);
    // ...
}
```

Update timeout error message (already says "5 minutes", still accurate).

## Acceptance Criteria

- [ ] Polling interval is 15 seconds
- [ ] Max iterations is 20
- [ ] Total timeout remains ~5 minutes
- [ ] Successful imports still detected correctly
- [ ] Timeout error message remains accurate

## Estimated Effort

**Trivial — 15 minutes**

Two-line change.

## Dependencies

- None
