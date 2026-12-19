using BakedWithLove.Api.Data.Configurations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Data;

internal static class ProvisioningDatabase
{
    internal static string ConnectionString(string path, SqliteOpenMode mode) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = SqliteStorage.ResolvePath(path),
            Mode = mode,
            ForeignKeys = true,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString();

    internal static bool Preflight(BakedWithLoveDbContext db, string path, bool initial = true)
    {
        using var connection = new SqliteConnection(ConnectionString(path, SqliteOpenMode.ReadOnly));
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: true);
        return Ready(db, transaction, initial);
    }

    internal static bool Ready(BakedWithLoveDbContext db, SqliteTransaction transaction, bool initial = true)
    {
        var connection = transaction.Connection!;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        object? Scalar(string sql)
        {
            command.CommandText = sql;
            return command.ExecuteScalar();
        }

        if (!StorageReadiness.HasRequiredSchema(connection, transaction)
            || Scalar("PRAGMA journal_mode") as string != "wal"
            || Scalar("PRAGMA foreign_keys") is not 1L
            || Scalar("PRAGMA integrity_check") as string != "ok"
            || Scalar("PRAGMA foreign_key_check") != null
            || Scalar("SELECT 1 FROM __EFMigrationsLock LIMIT 1") != null
            || initial && (Scalar("SELECT 1 FROM AspNetUsers LIMIT 1") != null
                || Scalar("SELECT 1 FROM Revisions LIMIT 1") != null))
            return false;

        // El alta inicial no debe ejecutarse sobre un esquema alterado o con disparadores ajenos.
        var guards = SchemaGuards.Statements().Select(sql => sql.TrimEnd(';').ReplaceLineEndings("\n"))
            .ToHashSet(StringComparer.Ordinal);
        command.CommandText = "SELECT sql FROM sqlite_schema WHERE type='trigger'";
        using (var reader = command.ExecuteReader())
            while (reader.Read())
                if (!guards.Remove(reader.GetString(0).ReplaceLineEndings("\n")))
                    return false;
        if (guards.Count != 0)
            return false;

        foreach (var table in db.Model.GetRelationalModel().Tables)
        {
            var columns = table.Columns.ToDictionary(column => column.Name);
            command.CommandText = $"SELECT name,type,\"notnull\",pk,hidden FROM pragma_table_xinfo('{table.Name}')";
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (!columns.Remove(reader.GetString(0), out var column))
                        return false;
                    // La reconstrucción de T07-B declara DraftKey como columna virtual sin tipo.
                    var draftKey = table.Name == "Revisions" && column.Name == "DraftKey";
                    if (reader.GetString(1) != (draftKey ? "" : column.StoreType)
                        || reader.GetInt32(4) != (draftKey ? 2 : 0)
                        || reader.GetBoolean(2) == column.IsNullable
                        || reader.GetBoolean(3) != table.PrimaryKey!.Columns.Contains(column))
                        return false;
                }
            }
            if (columns.Count != 0)
                return false;
            foreach (var index in table.Indexes)
            {
                if (Scalar($"""
                    SELECT "unique" FROM pragma_index_list('{table.Name}') WHERE name='{index.Name}'
                    """) is not long unique || (unique != 0) != index.IsUnique
                    || Scalar($"SELECT group_concat(name, ',') FROM (SELECT name FROM pragma_index_info('{index.Name}') ORDER BY seqno)")
                        as string != string.Join(",", index.Columns.Select(column => column.Name)))
                    return false;
            }
            foreach (var fk in table.ForeignKeyConstraints)
                for (var i = 0; i < fk.Columns.Count; i++)
                    if (Scalar($"""
                        SELECT 1 FROM pragma_foreign_key_list('{table.Name}')
                        WHERE "from"='{fk.Columns[i].Name}' AND "table"='{fk.PrincipalTable.Name}'
                        AND "to"='{fk.PrincipalColumns[i].Name}' AND seq={i}
                        AND replace(on_delete,' ','')=upper('{fk.OnDeleteAction}')
                        """) == null)
                        return false;
        }
        return true;
    }
}
