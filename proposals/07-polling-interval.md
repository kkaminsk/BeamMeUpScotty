# Proposal 07: Adjust Import Status Polling Interval

## Summary

Change the import status polling interval from 5 seconds to 15 seconds and adjust max iterations from 60 to 20, maintaining the ~5 minute timeout while reducing API calls by 66%.

## Current State

`Presentation/UploadProgressModel.cs`:

```csharp
for (int i = 0; i < 60; i++)
{
    await Task.Delay(5000);
    var status = await _graphService.CheckImportStatusAsync(importId);
    // ...
}
// Timeout message: "The import did not complete within 5 minutes."
```

**Current behavior**: 60 iterations × 5s = 300s (5 min), 60 API calls.

## Proposed Change

```csharp
for (int i = 0; i < 20; i++)
{
    await Task.Delay(15000);
    var status = await _graphService.CheckImportStatusAsync(importId);
    // ...
}
// Timeout message unchanged: "The import did not complete within 5 minutes."
```

**New behavior**: 20 iterations × 15s = 300s (5 min), 20 API calls.

Optionally, extract as constants:

```csharp
private const int PollIntervalMs = 15_000;
private const int MaxPollIterations = 20;
```

## Files to Modify

| File | Change |
|---|---|
| `Presentation/UploadProgressModel.cs` | Change `Task.Delay(5000)` → `Task.Delay(15000)`, `60` → `20` |

## Acceptance Criteria

- [ ] Polling interval is 15 seconds
- [ ] Maximum iterations is 20
- [ ] Total timeout remains ~5 minutes
- [ ] Successful imports are still detected correctly
- [ ] Error states are still detected correctly
- [ ] Progress UI still updates during polling

## Estimated Effort

**Trivial — 15 minutes**

Two-line change.

## Dependencies

- None
