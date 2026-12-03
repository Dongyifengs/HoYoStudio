using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;

namespace AnimeStudio
{
    // Temporary, disk-backed index. Entry payloads are not stored here.
    public sealed class AssetNameIndex : IDisposable
    {
        private readonly SqliteConnection connection;
        private SqliteTransaction transaction;
        private SqliteCommand insert;
        private int pendingRows;

        public AssetNameIndex(string path, bool create = false)
        {
            connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = create ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            connection.Open();
            if (!create) return;
            using (var setup = connection.CreateCommand())
            {
                setup.CommandText = "PRAGMA journal_mode=DELETE; PRAGMA synchronous=OFF; PRAGMA cache_size=-2048; CREATE TABLE assets (name TEXT NOT NULL, container TEXT NOT NULL, source TEXT NOT NULL, path_id INTEGER NOT NULL, type INTEGER NOT NULL, offset INTEGER NOT NULL);";
                setup.ExecuteNonQuery();
            }
            transaction = connection.BeginTransaction();
            insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO assets VALUES ($name,$container,$source,$id,$type,$offset)";
            foreach (var name in new[] { "$name", "$container", "$source", "$id", "$type", "$offset" })
                insert.Parameters.AddWithValue(name, "");
            insert.Prepare();
        }

        public void Add(IEnumerable<AssetEntry> entries)
        {
            foreach (var entry in entries)
            {
                insert.Parameters[0].Value = entry.Name ?? "";
                insert.Parameters[1].Value = entry.Container ?? "";
                insert.Parameters[2].Value = entry.Source ?? "";
                insert.Parameters[3].Value = entry.PathID;
                insert.Parameters[4].Value = (int)entry.Type;
                insert.Parameters[5].Value = entry.Offset;
                insert.ExecuteNonQuery();
                if (++pendingRows == 4096)
                {
                    transaction.Commit();
                    transaction.Dispose();
                    transaction = connection.BeginTransaction();
                    insert.Transaction = transaction;
                    pendingRows = 0;
                }
            }
        }

        public void Complete()
        {
            insert?.Dispose();
            insert = null;
            transaction?.Commit();
            transaction?.Dispose();
            transaction = null;
        }

        private bool filtered;

        public Dictionary<ClassIDType, long> TypeCounts()
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT type, count(*) FROM assets GROUP BY type";
            using var reader = command.ExecuteReader();
            var result = new Dictionary<ClassIDType, long>();
            while (reader.Read()) result.Add((ClassIDType)reader.GetInt32(0), reader.GetInt64(1));
            return result;
        }

        // Each browser query owns its connection and its ordered map of matching row IDs.
        public long Select(string search, IReadOnlyList<ClassIDType> types, string baseSearch = "")
        {
            filtered = types != null || !string.IsNullOrEmpty(search) || !string.IsNullOrEmpty(baseSearch);
            using var command = connection.CreateCommand();
            if (!filtered)
            {
                command.CommandText = "SELECT coalesce(max(rowid), 0) FROM assets";
                return (long)command.ExecuteScalar();
            }
            command.CommandText = "PRAGMA temp_store=FILE; CREATE TEMP TABLE matches (seq INTEGER PRIMARY KEY, asset INTEGER NOT NULL)";
            command.ExecuteNonQuery();
            var conditions = new List<string>();
            if (types != null)
            {
                var parameters = new List<string>();
                foreach (var type in types)
                {
                    var name = "$type" + parameters.Count;
                    parameters.Add(name);
                    command.Parameters.AddWithValue(name, (int)type);
                }
                conditions.Add(parameters.Count == 0 ? "0" : $"type IN ({string.Join(",", parameters)})");
            }
            if (!string.IsNullOrEmpty(search))
            {
                conditions.Add("(instr(lower(name), lower($search)) > 0 OR instr(lower(container), lower($search)) > 0)");
                command.Parameters.AddWithValue("$search", search);
            }
            if (!string.IsNullOrEmpty(baseSearch))
            {
                conditions.Add("(instr(lower(name), lower($baseSearch)) > 0 OR instr(lower(container), lower($baseSearch)) > 0)");
                command.Parameters.AddWithValue("$baseSearch", baseSearch);
            }
            command.CommandText = "INSERT INTO matches(asset) SELECT rowid FROM assets WHERE " + string.Join(" AND ", conditions) + " ORDER BY rowid";
            return command.ExecuteNonQuery();
        }

        public List<AssetEntry> Page(long offset, int limit)
        {
            using var command = connection.CreateCommand();
            command.CommandText = filtered
                ? "SELECT a.name,a.container,a.source,a.path_id,a.type,a.offset FROM matches m JOIN assets a ON a.rowid=m.asset WHERE m.seq > $offset ORDER BY m.seq LIMIT $limit"
                : "SELECT name,container,source,path_id,type,offset FROM assets WHERE rowid > $offset ORDER BY rowid LIMIT $limit";
            command.Parameters.AddWithValue("$limit", limit);
            command.Parameters.AddWithValue("$offset", offset);
            using var reader = command.ExecuteReader();
            var result = new List<AssetEntry>();
            while (reader.Read()) result.Add(new AssetEntry
            {
                Name = reader.GetString(0), Container = reader.GetString(1), Source = reader.GetString(2),
                PathID = reader.GetInt64(3), Type = (ClassIDType)reader.GetInt32(4), Offset = reader.GetInt64(5), Hash = ""
            });
            return result;
        }

        public void Dispose()
        {
            insert?.Dispose();
            transaction?.Dispose();
            connection.Dispose();
        }
    }
}
