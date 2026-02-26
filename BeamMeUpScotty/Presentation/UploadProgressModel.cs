using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BeamMeUpScotty.Presentation;

#pragma warning disable MVVMTK0045

public partial class UploadProgressModel : ObservableObject
{
    private readonly IGraphService _graphService;
    private readonly IAudioService _audioService;
    private readonly INavigationService _navigationService;
    private readonly ILogger<UploadProgressModel> _logger;

    public UploadProgressModel(
        IGraphService graphService,
        IAudioService audioService,
        INavigationService navigationService,
        ILogger<UploadProgressModel> logger)
    {
        _graphService = graphService;
        _audioService = audioService;
        _navigationService = navigationService;
        _logger = logger;
    }

    [ObservableProperty] private UploadStatus _status = new()
    {
        CurrentStep = UploadStep.Submitting,
        StatusMessage = "Preparing upload..."
    };

    [ObservableProperty] private bool _isComplete;
    [ObservableProperty] private bool _hasError;

    public async Task StartUploadAsync(UploadRequest request)
    {
        _logger.LogInformation("Starting upload for device {Serial}", request.Device.SerialNumber);

        try
        {
            Status = new UploadStatus
            {
                CurrentStep = UploadStep.Submitting,
                StatusMessage = "Submitting device identity..."
            };

            string importId;
            try
            {
                importId = await _graphService.UploadDeviceIdentityAsync(
                    request.Device, request.GroupTag);
                _logger.LogInformation("Device identity submitted, import ID: {ImportId}", importId);
            }
            catch (Microsoft.Graph.Models.ODataErrors.ODataError ex) when (ex.ResponseStatusCode == 409)
            {
                Status = new UploadStatus
                {
                    CurrentStep = UploadStep.Verified,
                    StatusMessage = "This device is already registered in Autopilot."
                };
                IsComplete = true;
                _audioService.Play("success");
                _logger.LogInformation("Device already registered in Autopilot");
                return;
            }

            // Poll for status — 20 iterations at 15s = 5 minutes
            for (int i = 0; i < 20; i++)
            {
                await Task.Delay(15000);

                var status = await _graphService.CheckImportStatusAsync(importId);
                Status = status;

                if (status.IsComplete)
                {
                    _audioService.Play("success");
                    IsComplete = true;
                    _logger.LogInformation("Upload completed successfully");
                    return;
                }

                if (status.HasError)
                {
                    HasError = true;
                    _logger.LogError("Upload failed: {Error}", status.ErrorDetail);
                    return;
                }
            }

            Status = new UploadStatus
            {
                CurrentStep = UploadStep.Error,
                StatusMessage = "Import timed out",
                ErrorDetail = "The import did not complete within 5 minutes."
            };
            HasError = true;
            _logger.LogError("Upload timed out");
        }
        catch (Exception ex)
        {
            Status = new UploadStatus
            {
                CurrentStep = UploadStep.Error,
                StatusMessage = "Upload failed",
                ErrorDetail = ex.Message
            };
            HasError = true;
            _logger.LogError(ex, "Upload failed");
        }
    }

    [RelayCommand]
    private void UploadAnotherDevice()
    {
        _navigationService.NavigateTo<MainModel>();
        _navigationService.ClearBackStack();
    }
}
