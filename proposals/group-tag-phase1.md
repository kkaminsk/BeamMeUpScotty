# Proposal: Confirm Group Tag in Phase 1 Scope

## Summary

Confirm that the Group Tag field remains in Phase 1 scope. It is already implemented and should be documented as an official Phase 1 feature.

## Current State

Group Tag is **already implemented**:

**MainPage.xaml:**
```xml
<TextBox Header="Group Tag (optional)"
         PlaceholderText="Enter group tag"
         Text="{Binding GroupTag, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"
         Visibility="{Binding DeviceInfo, Converter={StaticResource NullToCollapsed}}" />
```

**MainModel.cs:**
```csharp
public IState<string> GroupTag => State<string>.Value(this, () => string.Empty);
```

**GraphService.cs** (UploadDeviceIdentityAsync):
```csharp
var identity = new ImportedWindowsAutopilotDeviceIdentity
{
    // ...
    GroupTag = groupTag ?? string.Empty,
};
```

**UploadRequest record:**
```csharp
public sealed record UploadRequest(DeviceInfo Device, string? GroupTag);
```

## Proposed Change

No code changes required. This proposal documents that Group Tag is Phase 1 scope and should be preserved through the WinUI 3 migration.

### During Migration

Ensure the following are carried over:
1. `GroupTag` property on the MainViewModel
2. TextBox with two-way binding in MainPage.xaml
3. GroupTag passed through to `UploadDeviceIdentityAsync`
4. GroupTag included in the JSON export (see [json-export.md](json-export.md))

## Acceptance Criteria

- [ ] Group Tag text field visible on main page after hardware info retrieval
- [ ] Group Tag value passed to Graph API upload
- [ ] Group Tag included in JSON export
- [ ] Empty group tag sends empty string (not null) to API
- [ ] Two-way binding works (user can type and clear)

## Estimated Effort

**None — already implemented**

Just ensure it's preserved during the migration.

## Dependencies

- [migrate-to-winui3.md](migrate-to-winui3.md) — must port the field
- [json-export.md](json-export.md) — include GroupTag in export
