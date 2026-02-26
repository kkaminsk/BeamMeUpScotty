# Proposal: JSON Export for Offline Scenarios

## Summary

Add an "Export JSON" button that saves the hardware hash data as a JSON file for offline scenarios where the device has no internet connectivity.

## Current State

**File:** `Presentation/MainPage.xaml`

Only has an "Upload to Intune" button. No way to save data locally for offline transfer.

**File:** `Presentation/MainModel.cs`

No export functionality.

## Proposed Change

Add an "Export JSON" button next to "Upload to Intune" that uses the Windows file picker to save device info + group tag as a JSON file.

## Implementation Details

### Modify: MainPage.xaml

Add export button alongside upload:
```xml
<!-- Action Buttons -->
<Grid ColumnSpacing="8"
      Visibility="{x:Bind ViewModel.DeviceInfo, Converter={StaticResource NullToCollapsed}, Mode=OneWay}">
  <Grid.ColumnDefinitions>
    <ColumnDefinition Width="*" />
    <ColumnDefinition Width="*" />
  </Grid.ColumnDefinitions>

  <Button Content="💾 Export JSON"
          Command="{x:Bind ViewModel.ExportJsonCommand}"
          HorizontalAlignment="Stretch"
          MinHeight="44"
          Grid.Column="0" />

  <Button Content="⬆️ Upload to Intune"
          Command="{x:Bind ViewModel.UploadToIntuneCommand}"
          HorizontalAlignment="Stretch"
          Style="{StaticResource AccentButtonStyle}"
          MinHeight="44"
          Grid.Column="1" />
</Grid>
```

### Modify: MainViewModel.cs

```csharp
[RelayCommand]
private async Task ExportJsonAsync(CancellationToken ct)
{
    if (DeviceInfo is null) return;

    var picker = new Windows.Storage.Pickers.FileSavePicker();

    // Get the window handle for the picker
    var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
    WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

    picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop;
    picker.SuggestedFileName = $"AutopilotHash_{DeviceInfo.SerialNumber}";
    picker.FileTypeChoices.Add("JSON File", new List<string> { ".json" });

    var file = await picker.PickSaveFileAsync();
    if (file is null) return;

    var export = new
    {
        DeviceInfo.SerialNumber,
        DeviceInfo.Manufacturer,
        DeviceInfo.Model,
        DeviceInfo.HardwareHash,
        DeviceInfo.ProductKeyID,
        GroupTag = string.IsNullOrWhiteSpace(GroupTag) ? null : GroupTag,
        ExportedAt = DateTimeOffset.UtcNow,
        ExportedFrom = Environment.MachineName
    };

    var json = System.Text.Json.JsonSerializer.Serialize(export, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true
    });

    await Windows.Storage.FileIO.WriteTextAsync(file, json);
    StatusMessage = $"✅ Exported to {file.Name}";
}
```

### Example Output JSON

```json
{
  "SerialNumber": "ABC123",
  "Manufacturer": "Dell Inc.",
  "Model": "Latitude 5540",
  "HardwareHash": "base64encodedstring...",
  "ProductKeyID": "XXXXX-XXXXX-XXXXX-XXXXX",
  "GroupTag": "IT-Department",
  "ExportedAt": "2026-02-18T15:30:00+00:00",
  "ExportedFrom": "DESKTOP-ABC123"
}
```

## Acceptance Criteria

- [ ] "Export JSON" button visible when device info is loaded
- [ ] File save picker opens with `.json` extension and suggested filename
- [ ] JSON contains all device fields + group tag + metadata
- [ ] JSON is formatted with indentation for readability
- [ ] Status message confirms successful export
- [ ] Works when device has no internet (offline scenario)
- [ ] Cancelling the picker does not throw an error

## Estimated Effort

**Small — 2-3 hours**

One new command method + XAML button.

## Dependencies

- None (works with current or post-migration architecture)
