using BeamMeUpScotty.Models;
using BeamMeUpScotty.Services;

namespace BeamMeUpScotty.Presentation;

public partial record UploadProgressModel
{
    private readonly IGraphService _graphService;
    private readonly IAudioService _audioService;
    private readonly INavigator _navigator;

    public UploadProgressModel(
        IGraphService graphService,
        IAudioService audioService,
        INavigator navigator,
        UploadRequest uploadRequest)
    {
        _graphService = graphService;
        _audioService = audioService;
        _navigator = navigator;

        _ = StartUploadAsync(uploadRequest);
    }

    public IState<UploadStatus> Status => State<UploadStatus>.Value(this, () => new UploadStatus
    {
        CurrentStep = UploadStep.Submitting,
        StatusMessage = "Preparing upload..."
    });

    public IState<bool> IsComplete => State<bool>.Value(this, () => false);
    public IState<bool> HasError => State<bool>.Value(this, () => false);

    private async Task StartUploadAsync(UploadRequest request)
    {
        try
        {
            await Status.UpdateAsync(_ => new UploadStatus
            {
                CurrentStep = UploadStep.Submitting,
                StatusMessage = "Submitting device identity..."
            }, CancellationToken.None);

            string importId;
            try
            {
                importId = await _graphService.UploadDeviceIdentityAsync(
                    request.Device, request.GroupTag);
            }
            catch (Microsoft.Graph.Models.ODataErrors.ODataError ex) when (ex.ResponseStatusCode == 409)
            {
                await Status.UpdateAsync(_ => new UploadStatus
                {
                    CurrentStep = UploadStep.Verified,
                    StatusMessage = "This device is already registered in Autopilot."
                }, CancellationToken.None);
                await IsComplete.UpdateAsync(_ => true, CancellationToken.None);
                _audioService.Play("success");
                return;
            }

            // Poll for status
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(5000);

                var status = await _graphService.CheckImportStatusAsync(importId);
                await Status.UpdateAsync(_ => status, CancellationToken.None);

                if (status.IsComplete)
                {
                    _audioService.Play("success");
                    await IsComplete.UpdateAsync(_ => true, CancellationToken.None);
                    return;
                }

                if (status.HasError)
                {
                    await HasError.UpdateAsync(_ => true, CancellationToken.None);
                    return;
                }
            }

            await Status.UpdateAsync(_ => new UploadStatus
            {
                CurrentStep = UploadStep.Error,
                StatusMessage = "Import timed out",
                ErrorDetail = "The import did not complete within 5 minutes."
            }, CancellationToken.None);
            await HasError.UpdateAsync(_ => true, CancellationToken.None);
        }
        catch (Exception ex)
        {
            await Status.UpdateAsync(_ => new UploadStatus
            {
                CurrentStep = UploadStep.Error,
                StatusMessage = "Upload failed",
                ErrorDetail = ex.Message
            }, CancellationToken.None);
            await HasError.UpdateAsync(_ => true, CancellationToken.None);
        }
    }

    public async ValueTask UploadAnotherDevice(CancellationToken ct)
    {
        await _navigator.NavigateViewModelAsync<MainModel>(this,
            qualifier: Qualifiers.ClearBackStack, cancellation: ct);
    }
}
