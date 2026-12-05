using Microsoft.Data.Sqlite;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed class CompletionDatabase(string connectionString)
{
    internal static async Task<CompletionDatabase> OpenAsync(IStateDirectoryLease directory, CancellationToken token, AgentCommand? agent = null)
    {
        const string file = "completion-v1.db";
        string path = Path.Combine(directory.StateDirectory, file);
        agent ??= await AgentCommand.ReadOrCreateAsync(directory, token);
        var database = new CompletionDatabase(new SqliteConnectionStringBuilder
        { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        if (agent.CompletionStore is { } recorded)
        {
            await directory.PrepareFileAsync(file, StateFileMode.OpenExisting, token);
            database.VerifyIdentity(recorded);
        }
        else
        {
            // CreateNew also rejects a lone ledger from an incomplete restore or initialization.
            await directory.PrepareFileAsync(file, StateFileMode.CreateNew, token);
            Guid identity = Guid.NewGuid();
            database.Initialize(identity);
            await (agent with { CompletionStore = identity }).SaveAsync(directory, true, token);
        }
        return database;
    }

    private void Initialize(Guid identity) => Write("""
        BEGIN;
        CREATE TABLE owner(version INTEGER PRIMARY KEY, ledger TEXT NOT NULL, drain TEXT);
        CREATE TABLE routes(
            id TEXT PRIMARY KEY, installation TEXT NOT NULL, principal TEXT NOT NULL,
            conversation TEXT NOT NULL, revoked INTEGER NOT NULL DEFAULT 0);
        CREATE TABLE intents(
            request TEXT PRIMARY KEY, route TEXT NOT NULL, fingerprint TEXT NOT NULL, event TEXT UNIQUE NOT NULL,
            cursor INTEGER, state TEXT, certainty TEXT, sha TEXT, UNIQUE(route,cursor));
        INSERT INTO owner(version,ledger) VALUES(2,$identity);
        COMMIT;
        """, ("$identity", identity));

    private void VerifyIdentity(Guid expected)
    {
        var owners = Query("SELECT version,ledger FROM owner", row => (Version: row.GetInt32(0), Id: row.GetGuid(1)));
        if (owners.Count != 1 || owners[0].Id != expected || owners[0].Version is not (1 or 2))
            throw new InvalidDataException("Completion ledger identity or schema does not match its owner.");
        if (owners[0].Version == 1)
            Write("BEGIN; ALTER TABLE owner ADD COLUMN drain TEXT; UPDATE owner SET version=2 WHERE version=1; COMMIT;");
        Query<Guid?>("SELECT drain FROM owner", row => row.IsDBNull(0) ? null : row.GetGuid(0));
        // Prepare the full persisted projection, including on an empty or fully revoked workspace.
        Query("""
            SELECT routes.id,installation,principal,conversation,revoked,request,route,fingerprint,event,cursor,state,certainty,sha
            FROM routes,intents WHERE 0
            """, _ => 0);
    }

    private SqliteConnection Connect()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, (string, object?)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value is Guid guid ? guid.ToString("D") : value ?? DBNull.Value);
        return command;
    }

    internal int Write(string sql, params (string, object?)[] parameters)
    {
        using var connection = Connect();
        using var command = Command(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    internal List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string, object?)[] parameters)
    {
        using var connection = Connect();
        using var command = Command(connection, sql, parameters);
        using var rows = command.ExecuteReader();
        var result = new List<T>();
        while (rows.Read()) result.Add(read(rows));
        return result;
    }
}
