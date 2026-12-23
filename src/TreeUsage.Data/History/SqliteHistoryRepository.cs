using System.Globalization;
using Microsoft.Data.Sqlite;
using TreeUsage.Core.Model;

namespace TreeUsage.Data.History;

/// <summary>
/// History in a SQLite file. Each call opens its own connection, so the repository can be used
/// from background threads. Schema version is kept in <c>PRAGMA user_version</c>.
/// </summary>
public sealed class SqliteHistoryRepository : IHistoryRepository
{
    private const int SchemaVersion = 1;

    private readonly string _connectionString;
    private readonly object _initLock = new();
    private bool _initialized;

    public SqliteHistoryRepository(string databasePath)
    {
        DatabasePath = databasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false, // the file can be moved or deleted while the app runs; calls are infrequent
        }.ToString();
    }

    public string DatabasePath { get; }

    /// <summary>Default location: ~/.local/share/TreeUsage/history.db (Windows: %LOCALAPPDATA%\TreeUsage).</summary>
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TreeUsage", "history.db");

    public long Save(ScanResult result, long minFolderBytes = HistoryDefaults.MinFolderBytes)
    {
        var root = result.Root;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        using (var insertScan = connection.CreateCommand())
        {
            insertScan.Transaction = transaction;
            insertScan.CommandText = """
                INSERT INTO scans (root_path, started_utc, duration_ms, size, allocated, file_count, folder_count, error_count)
                VALUES ($root, $started, $duration, $size, $allocated, $files, $folders, $errors);
                SELECT last_insert_rowid();
                """;
            insertScan.Parameters.AddWithValue("$root", NormalizeRoot(root.FullPath));
            insertScan.Parameters.AddWithValue("$started", result.StartedUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            insertScan.Parameters.AddWithValue("$duration", (long)result.Duration.TotalMilliseconds);
            insertScan.Parameters.AddWithValue("$size", root.Size);
            insertScan.Parameters.AddWithValue("$allocated", root.Allocated);
            insertScan.Parameters.AddWithValue("$files", root.FileCount);
            insertScan.Parameters.AddWithValue("$folders", root.FolderCount);
            insertScan.Parameters.AddWithValue("$errors", result.ErrorCount);
            var scanId = (long)insertScan.ExecuteScalar()!;

            using var insertFolder = connection.CreateCommand();
            insertFolder.Transaction = transaction;
            insertFolder.CommandText = """
                INSERT INTO folders (scan_id, path, size, allocated, file_count, folder_count)
                VALUES ($scan, $path, $size, $allocated, $files, $folders);
                """;
            var pScan = insertFolder.Parameters.Add("$scan", SqliteType.Integer);
            var pPath = insertFolder.Parameters.Add("$path", SqliteType.Text);
            var pSize = insertFolder.Parameters.Add("$size", SqliteType.Integer);
            var pAllocated = insertFolder.Parameters.Add("$allocated", SqliteType.Integer);
            var pFiles = insertFolder.Parameters.Add("$files", SqliteType.Integer);
            var pFolders = insertFolder.Parameters.Add("$folders", SqliteType.Integer);
            insertFolder.Prepare();
            pScan.Value = scanId;

            // Pre-order walk; children of a folder below the minimum are smaller still and are skipped.
            var stack = new Stack<(DirectoryNode Node, string Path)>();
            stack.Push((root, string.Empty));
            while (stack.Count > 0)
            {
                var (node, path) = stack.Pop();
                pPath.Value = path;
                pSize.Value = node.Size;
                pAllocated.Value = node.Allocated;
                pFiles.Value = node.FileCount;
                pFolders.Value = node.FolderCount;
                insertFolder.ExecuteNonQuery();

                foreach (var child in node.Directories)
                {
                    if (Math.Max(child.Size, child.Allocated) >= minFolderBytes)
                    {
                        stack.Push((child, path.Length == 0 ? child.Name : path + "/" + child.Name));
                    }
                }
            }

            transaction.Commit();
            return scanId;
        }
    }

    public int Prune(string rootPath, int keep)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM scans WHERE root_path = $root AND id NOT IN (
                SELECT id FROM scans WHERE root_path = $root ORDER BY started_utc DESC, id DESC LIMIT $keep);
            """;
        command.Parameters.AddWithValue("$root", NormalizeRoot(rootPath));
        command.Parameters.AddWithValue("$keep", Math.Max(1, keep));
        return command.ExecuteNonQuery();
    }

    public IReadOnlyList<string> Roots()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT root_path FROM scans GROUP BY root_path ORDER BY MAX(started_utc) DESC;";
        using var reader = command.ExecuteReader();
        var roots = new List<string>();
        while (reader.Read())
        {
            roots.Add(reader.GetString(0));
        }

        return roots;
    }

    public IReadOnlyList<ScanSummary> Scans(string rootPath)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, root_path, started_utc, duration_ms, size, allocated, file_count, folder_count, error_count
            FROM scans WHERE root_path = $root ORDER BY started_utc DESC, id DESC;
            """;
        command.Parameters.AddWithValue("$root", NormalizeRoot(rootPath));
        using var reader = command.ExecuteReader();
        var scans = new List<ScanSummary>();
        while (reader.Read())
        {
            scans.Add(new ScanSummary(
                reader.GetInt64(0),
                reader.GetString(1),
                DateTime.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                TimeSpan.FromMilliseconds(reader.GetInt64(3)),
                reader.GetInt64(4),
                reader.GetInt64(5),
                reader.GetInt64(6),
                reader.GetInt64(7),
                reader.GetInt32(8)));
        }

        return scans;
    }

    public IReadOnlyList<FolderRecord> Folders(long scanId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT path, size, allocated, file_count, folder_count FROM folders WHERE scan_id = $scan ORDER BY path;";
        command.Parameters.AddWithValue("$scan", scanId);
        using var reader = command.ExecuteReader();
        var folders = new List<FolderRecord>();
        while (reader.Read())
        {
            folders.Add(new FolderRecord(reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4)));
        }

        return folders;
    }

    public IReadOnlyList<FolderChange> Compare(long olderScanId, long newerScanId)
    {
        var before = Folders(olderScanId).ToDictionary(f => f.RelativePath, StringComparer.Ordinal);
        var after = Folders(newerScanId).ToDictionary(f => f.RelativePath, StringComparer.Ordinal);
        return before.Keys.Union(after.Keys, StringComparer.Ordinal)
            .Select(p => new FolderChange(p, before.GetValueOrDefault(p), after.GetValueOrDefault(p)))
            .OrderByDescending(c => Math.Abs(c.AllocatedDelta))
            .ThenByDescending(c => Math.Abs(c.SizeDelta))
            .ThenBy(c => c.RelativePath, StringComparer.Ordinal)
            .ToList();
    }

    public bool Delete(long scanId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM scans WHERE id = $id;";
        command.Parameters.AddWithValue("$id", scanId);
        return command.ExecuteNonQuery() > 0;
    }

    /// <summary>Root path without trailing separators (except for "/" and drive roots like "C:\").</summary>
    public static string NormalizeRoot(string path)
    {
        var trimmed = path.TrimEnd('/', '\\');
        if (trimmed.Length == 0)
        {
            return path.Length > 0 ? path[..1] : path;
        }

        return trimmed.Length == 2 && trimmed[1] == ':' ? trimmed + "\\" : trimmed;
    }

    private SqliteConnection Open()
    {
        if (Path.GetDirectoryName(DatabasePath) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }

        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA foreign_keys = ON;";
                pragma.ExecuteNonQuery();
            }

            EnsureSchema(connection);
            return connection;
        }
        catch
        {
            connection.Dispose(); // otherwise the file stays locked on Windows, e.g. after refusing a newer schema
            throw;
        }
    }

    private void EnsureSchema(SqliteConnection connection)
    {
        lock (_initLock)
        {
            if (_initialized)
            {
                return;
            }

            using var version = connection.CreateCommand();
            version.CommandText = "PRAGMA user_version;";
            var current = Convert.ToInt32(version.ExecuteScalar(), CultureInfo.InvariantCulture);
            if (current > SchemaVersion)
            {
                throw new InvalidOperationException(
                    $"The history database was created by a newer version of TreeUsage (schema {current}).");
            }

            if (current < 1)
            {
                using var create = connection.CreateCommand();
                create.CommandText = """
                    CREATE TABLE IF NOT EXISTS scans (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        root_path TEXT NOT NULL,
                        started_utc TEXT NOT NULL,
                        duration_ms INTEGER NOT NULL,
                        size INTEGER NOT NULL,
                        allocated INTEGER NOT NULL,
                        file_count INTEGER NOT NULL,
                        folder_count INTEGER NOT NULL,
                        error_count INTEGER NOT NULL);
                    CREATE INDEX IF NOT EXISTS ix_scans_root ON scans (root_path, started_utc);
                    CREATE TABLE IF NOT EXISTS folders (
                        scan_id INTEGER NOT NULL REFERENCES scans (id) ON DELETE CASCADE,
                        path TEXT NOT NULL,
                        size INTEGER NOT NULL,
                        allocated INTEGER NOT NULL,
                        file_count INTEGER NOT NULL,
                        folder_count INTEGER NOT NULL,
                        PRIMARY KEY (scan_id, path)) WITHOUT ROWID;
                    PRAGMA user_version = 1;
                    """;
                create.ExecuteNonQuery();
            }

            _initialized = true;
        }
    }
}
