namespace CyberManagementSystem.Services;

/// <summary>NFR Audit: every session, payment and device-status change is recorded.</summary>
public interface IAuditService
{
    void Log(string action, int? userId, string details);
}

/// <summary>
/// Writes one line per event to logs/audit-yyyy-MM-dd.log.
/// We use a text file (not a 9th table) so the database stays exactly the 8-table ERD.
/// </summary>
public class FileAuditService : IAuditService
{
    private readonly string _folder;
    private static readonly object Gate = new();   // one writer at a time

    public FileAuditService(string folder)
    {
        _folder = folder;
        Directory.CreateDirectory(_folder);
    }

    public void Log(string action, int? userId, string details)
    {
        var now = DateTime.Now;
        var line = $"{now:yyyy-MM-dd HH:mm:ss} | {action,-16} | user={(userId?.ToString() ?? "system")} | {details}";
        lock (Gate)
            File.AppendAllText(Path.Combine(_folder, $"audit-{now:yyyy-MM-dd}.log"), line + Environment.NewLine);
    }

    /// <summary>Last lines of today's log, used by the admin "Audit log" page.</summary>
    public static IEnumerable<string> ReadRecent(string folder, int max = 200)
    {
        var file = Path.Combine(folder, $"audit-{DateTime.Now:yyyy-MM-dd}.log");
        return File.Exists(file) ? File.ReadLines(file).Reverse().Take(max) : Enumerable.Empty<string>();
    }
}
