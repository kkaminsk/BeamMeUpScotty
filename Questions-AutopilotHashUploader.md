# Autopilot Hardware Hash Uploader — Questions

Clarification items from spec review (`ApplicationSpecification-AutopilotHashUploader.md`).

---

## Architecture & Framework

1. **Why Uno Platform over WinUI 3 directly?** The app targets Windows-only (`net9.0-windows10.0.22621`) with no cross-platform plans in Phase 1. Uno adds abstraction overhead, larger binary size, and dependency on Uno-specific patterns (MVUX, `AutoLayout`, `.WithUnoHelpers()`). A plain WinUI 3 / Windows App SDK project would be simpler and have fewer moving parts. Is cross-platform a genuine future goal, or can we simplify to native WinUI 3? Go to WinUI3 is ok if it is helpful.

2. **MVUX vs MVVM?** MVUX is Uno-specific and less widely documented than MVVM with CommunityToolkit.Mvvm. If cross-platform isn't needed, standard MVVM would be more maintainable and easier to hire for. Preference? no cross platform

3. **.NET 9 target** — .NET 9 is STS (support ends May 2026). Should this target .NET 8 LTS instead, or is the short lifecycle acceptable given the app's scope? Use .net 10 LTS.

---

## Authentication & Security

4. **Bootstrap app distribution** — The spec says a multi-tenant bootstrap app must be "pre-created" with `Application.ReadWrite.All` delegated permission. Who creates this? Is this a Big Hat Group-owned registration in a central tenant? How is the bootstrap Client ID distributed to technicians (baked into the MSIX, configurable)? When uploading the application should do this.

5. **Bootstrap app risk** — `Application.ReadWrite.All` is a very powerful permission. A compromised app or token could create/modify any app registration in the tenant. Has this been weighed against alternatives like:
   - Manual app registration (script-assisted, tech runs once)? App assist
   - Pre-provisioned per-tenant app registrations deployed via Intune? No
   - A setup script that uses `az cli` instead of Graph SDK? Add a powershell script for some use cases.

6. **Multi-tenant bootstrap app** — The spec says `signInAudience: "AzureADMyOrg"` for the *created* app but the bootstrap app itself is multi-tenant. Does the bootstrap app need admin consent in each target tenant, or is the interactive login sufficient? What's the consent flow for new tenants? Interactive is fine.

7. **Client secret vs certificate** — Phase 1 uses a client secret with 2-year expiry. Phase 3 lists certificate-based auth. Given the credential is DPAPI-encrypted locally, is the 2-year secret acceptable, or should we start with certificates to avoid the expiry management overhead? Create and manage certificates.

8. **DPAPI scope** — `DataProtectionScope.CurrentUser` means credentials are tied to one Windows user profile. If the app is deployed via Intune to shared devices or kiosks, each user would need to run setup separately. Is this intentional? Should the app support `LocalMachine` scope as an option? No as user only.

---

## Hardware Hash Retrieval

9. **PowerShell dependency** — The spec uses `powershell.exe` (Windows PowerShell 5.1). Should this use `pwsh.exe` (PowerShell 7+) where available, or is 5.1 the deliberate target for broadest compatibility on OEM machines? Only if PowerShell 7 is present will you use it.

10. **Admin requirement clarity** — Section 9.3 says the CIM namespace "requires the device to not already be enrolled in MDM, or requires elevated privileges." This is a significant constraint. On devices already MDM-enrolled (existing fleet), will this tool work at all? What's the primary use case — new/bare-metal devices only, or also re-registering existing devices? I would like an administrator to log in install the application using Winget and get the hardware hash. I am hoping that the application itself does not need elevation but it it is required it must be handled by the specifciation.

11. **Process execution security** — The spec hardcodes the PowerShell script in C# and runs via `Process.Start`. The `allowElevation` capability in the MSIX manifest is noted. Does the app prompt for UAC elevation, or does it expect the technician to run it as admin? Should there be an explicit elevation check at startup with a clear message? Explicit check and message.

12. **Error on MDM-enrolled devices** — If the `MDM_DevDetail_Ext01` CIM class isn't accessible, the app throws a generic `HardwareHashException`. Should there be a specific detection path for "this device is already enrolled" vs "WMI access denied" vs "class not found"? Say the device is already enrolled.

---

## UX & Workflow

13. **Single device at a time** — The spec explicitly excludes bulk import. In practice, technicians often image batches of 10-50 devices. Is the workflow truly one-at-a-time (retrieve → review → upload → next device), or should the app keep a session log and support "Upload Another" without re-authenticating? This will only upload one at a time.

14. **Audio feedback rationale** — The spec includes three audio cues. Is this a firm requirement, or a nice-to-have? Any specific sounds in mind, or should generic system sounds suffice? Should there be a mute/volume setting? No just sounds.

15. **Copy buttons on each field** — Is there a scenario where technicians need to copy individual fields (serial number, manufacturer, etc.)? Or is the primary action always "upload the whole thing"? This affects whether copy buttons add value or clutter. Leave as is.

16. **Group tag field** — Listed in Phase 2 but the Main View wireframe already shows it. Should it be included in Phase 1? Yes

17. **Offline scenario** — If a technician is on-site with no internet, should the app support saving the hardware hash locally (JSON/CSV) for later upload? Or is connectivity always assumed? Add a json export button.

---

## Graph API & Intune

18. **Beta API stability** — The upload endpoint (`/beta/deviceManagement/importedWindowsAutopilotDeviceIdentities`) is on the beta Graph API. Microsoft can change or remove beta endpoints without notice. Is there an accepted risk here, or should we check if this has moved to v1.0? Use beta

19. **Import polling strategy** — The spec shows polling the import status but doesn't define the interval or timeout. What polling interval (e.g., 2s, 5s, 10s)? Max timeout before giving up (e.g., 5 minutes)? 15 seconds

20. **Duplicate handling** — The spec maps HTTP 409 to "already registered." In practice, the Graph API may return different error structures for duplicates vs conflicts. Has this been tested, or is the 409 mapping assumed? Assume for now.

---

## Packaging & Distribution

21. **Primary distribution method** — Sideload, Intune LOB, Microsoft Store, or SCCM? This affects signing requirements and the build pipeline. Which is the day-one target? Winget repository, sideload.

22. **Auto-update strategy** — Phase 2 mentions auto-update. For sideloaded MSIX, this requires App Installer configuration. Should the day-one package include an App Installer manifest pointing to a known URL, or is manual updates acceptable initially? Leave this out of scope and as a roadmap item for now.

23. **Code signing certificate** — Does Big Hat Group already have a code signing certificate, or does one need to be procured? This is a blocker for any non-dev distribution. Yes

---

## Testing & Quality

24. **Test strategy** — The spec lists a `Tests/` project but doesn't describe what's tested. Should there be unit tests for the Graph service, hardware hash parsing, and credential store? Integration tests against a real tenant? Any coverage targets?

25. **Test tenant** — Is there a dev/test Intune tenant available for integration testing, or will tests need to mock Graph API responses?

---

## Operational

26. **Logging** — The spec doesn't mention logging beyond error handling. Should the app write logs locally for troubleshooting (e.g., `%LOCALAPPDATA%\Beammeupscotty\logs\`)? Structured logging via Uno Extensions Logging? Yes log to the specified folder. %LOCALAPPDATA%\Beammeupscotty\logs\

27. **Telemetry** — Phase 3 mentions App Insights. Should Phase 1 include any anonymous usage telemetry, or strictly offline? Strictly offline

28. **Secret expiry monitoring** — The app warns 30 days before credential expiry. Who receives this warning — only the technician running the app, or should there be an external alert (email, Teams) to an admin? Yes it should check and warn on credentials.
