using Microsoft.Data.SqlClient;
using EmployeeManagement.Data;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Database backup & restore service.
/// Works with SQL Server. In mock mode, serializes data to JSON files.
/// </summary>
public static class BackupService
{
    /// <summary>
    /// Backup the SQL Server database to a .bak file.
    /// </summary>
    public static void BackupSqlDatabase(string backupFilePath)
    {
        AuthorizationService.Demand(AppPermission.ManageBackup);
        if (AppSettings.UseMockData)
            throw new Exception("Backup not available in demo mode. Connect to SQL Server first.");

        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandTimeout = 300; // 5 minutes
        // NOTE: no WITH COMPRESSION — SQL Server Express (the usual production edition here)
        // rejects compressed backups, which made backup fail only outside demo mode.
        // The database name comes from the live connection string, not a hard-coded literal.
        string database = new SqlConnectionStringBuilder(DatabaseHelper.ConnectionString).InitialCatalog;
        cmd.CommandText = $@"
            BACKUP DATABASE [{database.Replace("]", "]]", StringComparison.Ordinal)}]
            TO DISK = @Path
            WITH FORMAT, INIT,
                 NAME = 'EmployeeManagement Full Backup';";
        cmd.Parameters.AddWithValue("@Path", backupFilePath);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Restore the SQL Server database from a .bak file.
    /// WARNING: This replaces ALL current data!
    /// </summary>
    public static void RestoreSqlDatabase(string backupFilePath)
    {
        AuthorizationService.Demand(AppPermission.ManageBackup);
        if (AppSettings.UseMockData)
            throw new Exception("Restore not available in demo mode.");

        // Must connect to master to restore. Build that string with the builder: a plain
        // string Replace("EmployeeManagementDB", "master") also rewrote any password or
        // server name that happened to contain the database name.
        var builder = new SqlConnectionStringBuilder(DatabaseHelper.ConnectionString);
        string database = builder.InitialCatalog.Replace("]", "]]", StringComparison.Ordinal);
        builder.InitialCatalog = "master";
        using var conn = DatabaseHelper.GetConnection(builder.ConnectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandTimeout = 300;

        // Kick everyone off the database
        cmd.CommandText = $@"
            ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            RESTORE DATABASE [{database}]
            FROM DISK = @Path
            WITH REPLACE;
            ALTER DATABASE [{database}] SET MULTI_USER;";
        cmd.Parameters.AddWithValue("@Path", backupFilePath);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Get list of backup files in a folder.</summary>
    public static string[] GetBackupFiles(string folderPath)
    {
        AuthorizationService.Demand(AppPermission.ManageBackup);
        if (!Directory.Exists(folderPath)) return [];
        return Directory.GetFiles(folderPath, "*.bak")
            .OrderByDescending(f => new FileInfo(f).CreationTime)
            .ToArray();
    }

    /// <summary>Get default backup folder (next to exe).</summary>
    public static string GetDefaultBackupFolder()
    {
        var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
        return folder;
    }

    private static readonly string BackupFolderFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EmployeeManagement", "backup-folder.txt");

    /// <summary>
    /// The folder backups go to: the last folder the user picked (remembered between
    /// runs), or the default folder next to the executable when none was ever picked.
    /// </summary>
    public static string GetBackupFolder()
    {
        try
        {
            if (File.Exists(BackupFolderFile))
            {
                string saved = File.ReadAllText(BackupFolderFile).Trim();
                if (saved.Length > 0) return saved;
            }
        }
        catch { /* fall through to the default */ }
        return GetDefaultBackupFolder();
    }

    /// <summary>Remembers the backup folder so the next backup/exit prompt reuses it.</summary>
    public static void RememberBackupFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BackupFolderFile)!);
            File.WriteAllText(BackupFolderFile, folder.Trim());
        }
        catch { /* remembering the folder is best-effort */ }
    }

    /// <summary>Generate backup filename with timestamp.</summary>
    public static string GenerateBackupFileName()
        => $"EmpMgmt_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.bak";

    /// <summary>Auto-backup: keep last N backups, delete older ones.</summary>
    public static void CleanOldBackups(string folder, int keepLast = 10)
    {
        AuthorizationService.Demand(AppPermission.ManageBackup);
        var files = GetBackupFiles(folder);
        if (files.Length <= keepLast) return;
        foreach (var f in files.Skip(keepLast))
        {
            try { File.Delete(f); } catch { }
        }
    }
}
