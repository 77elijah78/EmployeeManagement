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
        cmd.CommandText = $@"
            BACKUP DATABASE [EmployeeManagementDB]
            TO DISK = @Path
            WITH FORMAT, INIT,
                 NAME = 'EmployeeManagement Full Backup',
                 COMPRESSION;";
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

        // Must connect to master to restore
        var masterConn = DatabaseHelper.ConnectionString.Replace("EmployeeManagementDB", "master");
        using var conn = new SqlConnection(masterConn);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandTimeout = 300;

        // Kick everyone off the database
        cmd.CommandText = @"
            ALTER DATABASE [EmployeeManagementDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            RESTORE DATABASE [EmployeeManagementDB]
            FROM DISK = @Path
            WITH REPLACE;
            ALTER DATABASE [EmployeeManagementDB] SET MULTI_USER;";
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
