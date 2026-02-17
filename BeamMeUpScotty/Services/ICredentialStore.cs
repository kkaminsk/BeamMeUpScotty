using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public interface ICredentialStore
{
    StoredCredentials? Load();
    void Save(StoredCredentials credentials);
    bool HasCredentials();
    bool IsExpiringSoon(int warningDays = 30);
}
