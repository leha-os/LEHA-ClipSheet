// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.IO;
using System.Text;
using System.Text.Json;
using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Models;
using Microsoft.Data.Sqlite;

namespace LEHA.ClipSheet.Data;

public sealed class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService(string? dbPath = null)
    {
        var resolved = dbPath ?? AppPaths.DatabasePath;
        var parent = Path.GetDirectoryName(resolved);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = resolved }.ToString();
        InitializeSchema();
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private void InitializeSchema()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS clips (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    content TEXT NOT NULL,
    content_type TEXT NOT NULL DEFAULT 'text',
    source_app TEXT NOT NULL DEFAULT '',
    device TEXT NOT NULL DEFAULT 'PC',
    created_at INTEGER NOT NULL,
    pinned INTEGER NOT NULL DEFAULT 0,
    category TEXT NOT NULL DEFAULT '',
    sync_status TEXT NOT NULL DEFAULT 'pending',
    exported INTEGER NOT NULL DEFAULT 0,
    sort_order INTEGER NOT NULL DEFAULT 0,
    image_path TEXT NOT NULL DEFAULT '',
    last_sync_error TEXT NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS idx_clips_created_at ON clips(created_at DESC);
CREATE INDEX IF NOT EXISTS idx_clips_sync_status ON clips(sync_status);
CREATE INDEX IF NOT EXISTS idx_clips_pinned ON clips(pinned DESC, sort_order DESC, created_at DESC);

CREATE TABLE IF NOT EXISTS snippets (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    title TEXT NOT NULL,
    content TEXT NOT NULL,
    category TEXT NOT NULL DEFAULT 'General',
    created_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS categories (
    name TEXT PRIMARY KEY,
    color_hex TEXT NOT NULL DEFAULT '#10B981'
);

INSERT OR IGNORE INTO categories (name, color_hex) VALUES
    ('Work', '#10B981'),
    ('Contacts', '#3B82F6'),
    ('Links', '#8B5CF6'),
    ('Codes', '#F59E0B'),
    ('Notes', '#71717A');
";
        cmd.ExecuteNonQuery();
    }

    public ClipItem? GetLatestClip()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, content, content_type, source_app, device, created_at, pinned, category, sync_status, exported, sort_order, image_path, last_sync_error FROM clips ORDER BY id DESC LIMIT 1";
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadClip(reader) : null;
    }

    public ClipItem InsertClip(string content, string contentType, string sourceApp, string device = "PC", string category = "", string imagePath = "")
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var conn = OpenConnection();
        using var maxCmd = conn.CreateCommand();
        maxCmd.CommandText = "SELECT COALESCE(MAX(sort_order), 0) + 1 FROM clips";
        var nextSort = Convert.ToInt32(maxCmd.ExecuteScalar());

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
INSERT INTO clips (content, content_type, source_app, device, created_at, pinned, category, sync_status, exported, sort_order, image_path, last_sync_error)
VALUES ($content, $type, $source, $device, $created, 0, $cat, 'pending', 0, $sort, $img, '');
SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$content", content);
        cmd.Parameters.AddWithValue("$type", contentType);
        cmd.Parameters.AddWithValue("$source", sourceApp);
        cmd.Parameters.AddWithValue("$device", device);
        cmd.Parameters.AddWithValue("$created", now);
        cmd.Parameters.AddWithValue("$cat", category);
        cmd.Parameters.AddWithValue("$sort", nextSort);
        cmd.Parameters.AddWithValue("$img", imagePath);
        var id = Convert.ToInt64(cmd.ExecuteScalar());

        return new ClipItem
        {
            Id = id,
            Content = content,
            ContentType = contentType,
            SourceApp = sourceApp,
            Device = device,
            CreatedAt = now,
            Category = category,
            SyncStatus = "pending",
            SortOrder = nextSort,
            ImagePath = imagePath
        };
    }

    public List<ClipItem> QueryClips(string search = "", string filter = "All", string category = "", string device = "All")
    {
        var list = new List<ClipItem>();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();

        var clauses = new List<string> { "1 = 1" };
        if (!string.IsNullOrWhiteSpace(search))
        {
            clauses.Add("(content LIKE $search OR source_app LIKE $search OR category LIKE $search)");
            cmd.Parameters.AddWithValue("$search", $"%{search.Trim()}%");
        }

        var normFilter = filter?.Trim() switch
        {
            "Tất cả" or "Tất cả loại" or "All Types" or "" or null => "All",
            "Văn bản" => "Text",
            "Liên kết" or "Links" => "Link",
            "Hình ảnh" or "Images" => "Image",
            "Đã ghim" => "Pinned",
            "Chưa đồng bộ" => "Unsynced",
            "Hôm nay" => "Today",
            _ => filter.Trim()
        };

        switch (normFilter)
        {
            case "Text": clauses.Add("content_type = 'text'"); break;
            case "Link": clauses.Add("content_type = 'url'"); break;
            case "Image": clauses.Add("content_type = 'image'"); break;
            case "Pinned": clauses.Add("pinned = 1"); break;
            case "Unsynced": clauses.Add("sync_status != 'synced'"); break;
            case "Today":
                var startOfDay = new DateTimeOffset(DateTime.Today).ToUnixTimeMilliseconds();
                clauses.Add("created_at >= $today");
                cmd.Parameters.AddWithValue("$today", startOfDay);
                break;
        }

        if (!string.IsNullOrWhiteSpace(category) &&
            category != "All" &&
            category != "All Categories" &&
            category != "Tất cả" &&
            category != "Tất cả danh mục")
        {
            clauses.Add("category = $category");
            cmd.Parameters.AddWithValue("$category", category);
        }

        if (!string.IsNullOrWhiteSpace(device) &&
            device != "All" &&
            device != "All Devices" &&
            device != "Tất cả" &&
            device != "Mọi thiết bị")
        {
            clauses.Add("device = $device");
            cmd.Parameters.AddWithValue("$device", device);
        }

        cmd.CommandText = $@"
SELECT id, content, content_type, source_app, device, created_at, pinned, category, sync_status, exported, sort_order, image_path, last_sync_error
FROM clips
WHERE {string.Join(" AND ", clauses)}
ORDER BY pinned DESC, sort_order DESC, created_at DESC
LIMIT 1000";

        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(ReadClip(reader));
        return list;
    }

    public List<ClipItem> GetUnsyncedClips()
    {
        var list = new List<ClipItem>();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT id, content, content_type, source_app, device, created_at, pinned, category, sync_status, exported, sort_order, image_path, last_sync_error
FROM clips
WHERE sync_status != 'synced'
ORDER BY created_at ASC";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(ReadClip(reader));
        return list;
    }

    public void UpdateClip(ClipItem item)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
UPDATE clips
SET content = $content, pinned = $pinned, category = $cat, sync_status = $sync, exported = $exp, sort_order = $sort, last_sync_error = $err
WHERE id = $id";
        cmd.Parameters.AddWithValue("$content", item.Content);
        cmd.Parameters.AddWithValue("$pinned", item.Pinned ? 1 : 0);
        cmd.Parameters.AddWithValue("$cat", item.Category);
        cmd.Parameters.AddWithValue("$sync", item.SyncStatus);
        cmd.Parameters.AddWithValue("$exp", item.Exported ? 1 : 0);
        cmd.Parameters.AddWithValue("$sort", item.SortOrder);
        cmd.Parameters.AddWithValue("$err", item.LastSyncError);
        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.ExecuteNonQuery();
    }

    public void MarkExported(IEnumerable<long> ids)
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        foreach (var id in ids)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "UPDATE clips SET exported = 1 WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void UpdateSyncStatus(IEnumerable<long> ids, string status, string error = "")
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        foreach (var id in ids)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "UPDATE clips SET sync_status = $status, last_sync_error = $err WHERE id = $id";
            cmd.Parameters.AddWithValue("$status", status);
            cmd.Parameters.AddWithValue("$err", error);
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void SwapSortOrder(ClipItem a, ClipItem b)
    {
        (a.SortOrder, b.SortOrder) = (b.SortOrder, a.SortOrder);
        UpdateClip(a);
        UpdateClip(b);
    }

    public void DeleteClips(IEnumerable<long> ids)
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        foreach (var id in ids)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM clips WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public int ClearUnpinned()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM clips WHERE pinned = 0";
        return cmd.ExecuteNonQuery();
    }

    public int PurgeExpiredUnpinned(int maxDays)
    {
        if (maxDays <= 0) return 0;
        var cutoff = DateTimeOffset.UtcNow.AddDays(-maxDays).ToUnixTimeMilliseconds();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM clips WHERE pinned = 0 AND created_at < $cutoff";
        cmd.Parameters.AddWithValue("$cutoff", cutoff);
        return cmd.ExecuteNonQuery();
    }

    // Snippets
    public List<SnippetItem> GetSnippets()
    {
        var list = new List<SnippetItem>();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, title, content, category, created_at FROM snippets ORDER BY id DESC";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new SnippetItem
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                Content = reader.GetString(2),
                Category = reader.GetString(3),
                CreatedAt = reader.GetInt64(4)
            });
        }
        return list;
    }

    public SnippetItem SaveSnippet(SnippetItem snippet)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        if (snippet.Id <= 0)
        {
            snippet.CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            cmd.CommandText = "INSERT INTO snippets (title, content, category, created_at) VALUES ($t, $c, $cat, $at); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$t", snippet.Title);
            cmd.Parameters.AddWithValue("$c", snippet.Content);
            cmd.Parameters.AddWithValue("$cat", snippet.Category);
            cmd.Parameters.AddWithValue("$at", snippet.CreatedAt);
            snippet.Id = Convert.ToInt64(cmd.ExecuteScalar());
        }
        else
        {
            cmd.CommandText = "UPDATE snippets SET title = $t, content = $c, category = $cat WHERE id = $id";
            cmd.Parameters.AddWithValue("$t", snippet.Title);
            cmd.Parameters.AddWithValue("$c", snippet.Content);
            cmd.Parameters.AddWithValue("$cat", snippet.Category);
            cmd.Parameters.AddWithValue("$id", snippet.Id);
            cmd.ExecuteNonQuery();
        }
        return snippet;
    }

    public void DeleteSnippet(long id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM snippets WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    // Categories
    public List<CategoryItem> GetCategories()
    {
        var list = new List<CategoryItem>();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name, color_hex FROM categories ORDER BY name ASC";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new CategoryItem { Name = reader.GetString(0), ColorHex = reader.GetString(1) });
        }
        return list;
    }

    public void SaveCategory(string name, string colorHex)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO categories (name, color_hex) VALUES ($n, $c)";
        cmd.Parameters.AddWithValue("$n", name.Trim());
        cmd.Parameters.AddWithValue("$c", colorHex.Trim());
        cmd.ExecuteNonQuery();
    }

    public StatisticsSnapshot GetStatistics()
    {
        var today = new DateTimeOffset(DateTime.Today).ToUnixTimeMilliseconds();
        using var conn = OpenConnection();
        int Scalar(string sql)
        {
            using var c = conn.CreateCommand();
            c.CommandText = sql;
            if (sql.Contains("$today")) c.Parameters.AddWithValue("$today", today);
            return Convert.ToInt32(c.ExecuteScalar());
        }

        return new StatisticsSnapshot
        {
            TotalClips = Scalar("SELECT COUNT(*) FROM clips"),
            TodayClips = Scalar("SELECT COUNT(*) FROM clips WHERE created_at >= $today"),
            SyncedClips = Scalar("SELECT COUNT(*) FROM clips WHERE sync_status = 'synced'"),
            PendingClips = Scalar("SELECT COUNT(*) FROM clips WHERE sync_status = 'pending'"),
            FailedClips = Scalar("SELECT COUNT(*) FROM clips WHERE sync_status = 'failed'"),
            PcClips = Scalar("SELECT COUNT(*) FROM clips WHERE device = 'PC'"),
            AndroidClips = Scalar("SELECT COUNT(*) FROM clips WHERE device = 'Android'"),
            PinnedClips = Scalar("SELECT COUNT(*) FROM clips WHERE pinned = 1")
        };
    }

    public void ExportJsonBackup(string filePath)
    {
        var payload = new BackupPayload
        {
            Clips = QueryClips(),
            Snippets = GetSnippets(),
            Categories = GetCategories()
        };
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json, Encoding.UTF8);
    }

    public int ImportJsonBackup(string filePath)
    {
        var json = File.ReadAllText(filePath, Encoding.UTF8);
        var payload = JsonSerializer.Deserialize<BackupPayload>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (payload == null) return 0;

        int imported = 0;
        foreach (var cat in payload.Categories) SaveCategory(cat.Name, cat.ColorHex);
        foreach (var sn in payload.Snippets)
        {
            sn.Id = 0;
            SaveSnippet(sn);
        }
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        foreach (var clip in payload.Clips)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
INSERT INTO clips (content, content_type, source_app, device, created_at, pinned, category, sync_status, exported, sort_order, image_path, last_sync_error)
VALUES ($content, $type, $source, $device, $created, $pinned, $cat, $sync, $exp, $sort, $img, $err)";
            cmd.Parameters.AddWithValue("$content", clip.Content);
            cmd.Parameters.AddWithValue("$type", clip.ContentType);
            cmd.Parameters.AddWithValue("$source", clip.SourceApp);
            cmd.Parameters.AddWithValue("$device", clip.Device);
            cmd.Parameters.AddWithValue("$created", clip.CreatedAt > 0 ? clip.CreatedAt : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$pinned", clip.Pinned ? 1 : 0);
            cmd.Parameters.AddWithValue("$cat", clip.Category);
            cmd.Parameters.AddWithValue("$sync", clip.SyncStatus);
            cmd.Parameters.AddWithValue("$exp", clip.Exported ? 1 : 0);
            cmd.Parameters.AddWithValue("$sort", clip.SortOrder);
            cmd.Parameters.AddWithValue("$img", clip.ImagePath);
            cmd.Parameters.AddWithValue("$err", clip.LastSyncError);
            cmd.ExecuteNonQuery();
            imported++;
        }
        tx.Commit();
        return imported;
    }

    public void ExportCsv(string filePath, IEnumerable<ClipItem> clips, ExportColumnOptions options)
    {
        var csv = SheetFormatter.FormatAsCsv(clips, options);
        File.WriteAllText(filePath, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static ClipItem ReadClip(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Content = r.GetString(1),
        ContentType = r.GetString(2),
        SourceApp = r.GetString(3),
        Device = r.GetString(4),
        CreatedAt = r.GetInt64(5),
        Pinned = r.GetInt32(6) == 1,
        Category = r.GetString(7),
        SyncStatus = r.GetString(8),
        Exported = r.GetInt32(9) == 1,
        SortOrder = r.GetInt32(10),
        ImagePath = r.GetString(11),
        LastSyncError = r.GetString(12)
    };
}
