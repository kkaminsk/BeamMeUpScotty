# Proposal 09: Confirm Group Tag in Phase 1 Scope

## Summary

Confirm that the Group Tag feature remains in Phase 1 scope. It is already implemented in the current codebase — this proposal documents it as an explicit deliverable and ensures it's preserved through all other migrations.

## Current State

Group Tag is **already fully implemented**:

### MainPage.xaml
```xml
<TextBox Header="Group Tag (optional)"
         PlaceholderText="Enter group tag"
         Text="{Binding GroupTag, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"
         AutomationProperties.Name="Group Tag"
         Visibility="{Binding DeviceInfo, Converter={StaticResource NullToCollapsed}}" />
```

### MainModel.cs
```csharp
public IState<string> GroupTag => State<string>.Value(this, () => string.Empty);

// In UploadToIntune:
var groupTag = await GroupTag;
await _navigator.NavigateViewModelAsync<UploadProgressModel>(this,
    data: new UploadRequest(device, groupTag), cancellation: ct);
```

### GraphService.cs
```csharp
var identity = new ImportedWindowsAutopilotDeviceIdentity
{
    SerialNumber = device.SerialNumber,
    HardwareIdentifier = Convert.FromBase64String(device.HardwareHash),
    ProductKey = device.ProductKeyID,
    GroupTag = groupTag ?? string.Empty,
};
```

### UploadRequest record
```csharp
public sealed record UploadRequest(DeviceInfo Device, string? GroupTag);
```

## Proposed Change

No code changes required. This proposal serves to:

1. **Document** Group Tag as an explicit Phase 1 feature
2. **Ensure** it is preserved through the WinUI 3 migration (proposal 01) and MVVM Toolkit migration (proposal 02)
3. **Include** Group Tag in the JSON export (proposal 06)

### Preservation Checklist for Other Proposals

When implementing proposal 01 (WinUI 3) and 02 (MVVM Toolkit):
- [ ] `GroupTag` property exists on `MainViewModel` as `[ObservableProperty]`
- [ ] `GroupTag` TextBox exists on `MainPage.xaml` with two-way binding
- [ ] `GroupTag` is passed to upload flow
- [ ] `GroupTag` is included in Graph API upload payload
- [ ] `GroupTag` is included in JSON export (proposal 06)

## Files Affected

None (documentation-only proposal).

## Acceptance Criteria

- [ ] Group Tag field is visible on main page after hardware info retrieval
- [ ] Group Tag is optional (empty string is valid)
- [ ] Group Tag value is sent to Graph API in the upload payload
- [ ] Group Tag is preserved through WinUI 3 and MVVM Toolkit migrations
- [ ] Group Tag is included in JSON export

## Estimated Effort

**None — 0 hours** (already implemented)

## Dependencies

- Proposal 01 and 02 must preserve this feature during migration
