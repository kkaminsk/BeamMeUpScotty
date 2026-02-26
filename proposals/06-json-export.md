# Proposal 06: JSON Export for Offline Scenarios

## Summary

Add a "Export JSON" button that allows saving hardware hash data as a JSON file for offline scenarios where the device has no internet connectivity or Graph API access isn't configured.

## Current State

The only way to use hardware hash data is to upload it directly to Intune via Graph API. There is no export option. The `MainPage.xaml` shows device info cards and an "Upload to Intune" button. Individual fields can be copied to clipboard.

## Proposed Change

### 1. Add Export Button to MainPage

Add an "Export JSON" button next to "Upload to Intune" in `MainPage.xaml`:

```xml
<!-- Action Buttons -->
<Grid ColumnSpacing="8"
      Visibility="{Binding DeviceInfo, Converter={StaticResource NullToCollapsed}}">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="*" />
    </Grid.ColumnDefinitions>

    <Button Content="💾 Export JSON"
            Command="{Binding ExportJsonCommand}"
            HorizontalAlignment="Stretch"
            Style="{StaticResource OutlinedButtonStyle}"
            MinHeight="44"
            Grid.Column="0" />

    <Button Content="⬆️ Upload to Intune"
            Command="{Binding UploadToIntuneCommand}"
            HorizontalAlignment="Stretch"
            Style="{StaticResource FilledButtonStyle}"
            MinHeight="44"
            Grid.Column="1" />
</Grid>
```

### 2. Add Export Command to MainViewModel

```csharp
[RelayCommand]
private async Task ExportJsonAsync(CancellationToken ct)
{
    if (DeviceInfo is null) return;

    var exportData = new
    {
        DeviceInfo.SerialNumber,
        DeviceInfo.HardwareHash,
        DeviceInfo.ProductKeyID,
        DeviceInfo.Manufacturer,
        DeviceInfo.Model,
        GroupTag = GroupTag ?? string.Empty,
        ExportedAt = DateTimeOffset.UtcNow,
        ExportedFrom = Environment.MachineName
    };

    var json = JsonSerializer.Serialize(exportData, new JsonSerializerOptions
    {
        WriteIndented = true
    });

    var savePicker = new FileSavePicker();
    savePicker.SuggestedStartLocation = PickerLocationId.Desktop;
    savePicker.FileTypeChoices.Add("JSON File", new List<string> { ".json" });
    savePicker.SuggestedFileName = $"autopilot-hash-{DeviceInfo.SerialNumber}";

    // WinUI 3 requires window handle for pickers
    var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
    WinRT.Interop.InitializeWithWindow.Initialize(savePicker, hwnd);

    var file = await savePicker.PickSaveFileAsync();
    if (file is null) return;

    await FileIO.WriteTextAsync(file, json);
    StatusMessage = $"✅ Exported to {file.Name}";
}
```

### 3. Example JSON Output

```json
{
  "SerialNumber": "ABC123DEF",
  "HardwareHash": "base64encodedstring...",
  "ProductKeyID": "XXXXX-XXXXX-XXXXX-XXXXX-XXXXX",
  "Manufacturer": "Dell Inc.",
  "Model": "Latitude 5540",
  "GroupTag": "IT-Department",
  "ExportedAt": "2026-02-18T15:30:00+00:00",
  "ExportedFrom": "DESKTOP-ABC123"
}
```

This JSON can later be used with `Import-AutopilotDevice` PowerShell cmdlet or uploaded manually through the Intune portal.

## Files to Modify

| File | Change |
|---|---|
| `Presentation/MainPage.xaml` | Add Export JSON button |
| `Presentation/MainModel.cs` (or `MainViewModel.cs`) | Add `ExportJsonAsync` command |
| `App.xaml.cs` | Expose `MainWindow` as static for picker HWND access |

## Acceptance Criteria

- [ ] "Export JSON" button appears next to "Upload to Intune" after hardware info is retrieved
- [ ] Clicking opens Windows file save picker
- [ ] Default filename includes the device serial number
- [ ] JSON includes all device info fields plus group tag
- [ ] JSON includes export metadata (timestamp, machine name)
- [ ] Success message shown after export
- [ ] Button is disabled/hidden when no device info is loaded
- [ ] File picker cancellation is handled gracefully (no error)

## Estimated Effort

**Small — 4-6 hours**

Simple feature addition with WinUI file picker integration.

## Dependencies

- None (can be done independently)
- Easier after proposal 01 (WinUI 3 migration) since file picker API is more straightforward
