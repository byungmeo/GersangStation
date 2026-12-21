namespace GersangStation.Shared.GersangWebsite.AccountSessions;

/// <summary>Operations on one live browser profile, invoked on its owner thread.</summary>
public interface IAccountSessionBrowser<TCookie>
{
    Task<SiteSession> ReadPageAsync(Uri page, CancellationToken token);
    Task LeavePageAsync(CancellationToken token);
    Task<IReadOnlyList<TCookie>> ReadCookiesAsync(CancellationToken token);
    string Domain(TCookie cookie);
    string? MemberId(TCookie cookie);
    TCookie Copy(TCookie cookie);
    bool IsValidAt(TCookie cookie, long unixSeconds);
    void Delete(TCookie cookie);
    void Restore(TCookie cookie);
    Task ResetStorageAndHistoryAsync(IEnumerable<string> origins, CancellationToken token);
}
