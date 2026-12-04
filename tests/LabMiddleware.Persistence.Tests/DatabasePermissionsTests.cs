using LabMiddleware.Persistence.Tests.TestData;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace LabMiddleware.Persistence.Tests;

/// <summary>
/// Lo recibido es inmutable también para la base (doc 03 §1, regla 5 de CLAUDE.md): el rol del servicio no puede
/// editar ni borrar, aunque un error del programa lo intentara. Solo la purga puede borrar.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class DatabasePermissionsTests
{
    [SetUp]
    public async Task SaveOneMessageAsync()
    {
        await TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);

        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        var store = new ReceivedMessageStore(factory);
        await store.SaveMessageAsync(SampleMessages.PatientMessage(Guid.NewGuid()), CancellationToken.None);
    }

    [TestCase("UPDATE raw_message SET bytes = '\\x00'")]
    [TestCase("DELETE FROM raw_message")]
    [TestCase("UPDATE received_result SET value_text = '1'")]
    [TestCase("DELETE FROM received_result")]
    [TestCase("UPDATE device_connection SET remote_address = '10.0.0.1'")]
    [TestCase("DELETE FROM device_connection")]
    [TestCase("UPDATE device SET active = false")]
    [TestCase("UPDATE pdf_document SET status = 'Rejected'")]
    [TestCase("DELETE FROM pdf_document")]
    [TestCase("DELETE FROM protocol")]
    [TestCase("DELETE FROM protocol_determination")]
    [TestCase("DELETE FROM review_case")]
    public void AppRole_CannotChangeWhatWasReceived(string sql)
    {
        PostgresException? exception = Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(DatabaseSetUp.Connections.App, sql));

        Assert.That(exception?.SqlState, Is.EqualTo(PostgresErrorCodes.InsufficientPrivilege));
    }

    // H6 y H10a: del catálogo y el mapeo, el servicio solo puede cambiar la variante activa y los decimales.
    [TestCase("UPDATE test_mapping SET test_code = 'x'")]
    [TestCase("UPDATE lis_practice SET name = 'x'")]
    [TestCase("DELETE FROM test_mapping")]
    [TestCase("INSERT INTO lis_practice (code, name, kind, active) VALUES ('999', 'X', 'Simple', true)")]
    [TestCase("DELETE FROM lis_practice_item")]
    public void AppRole_CannotChangeTheCatalogYet(string sql)
    {
        PostgresException? exception = Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(DatabaseSetUp.Connections.App, sql));

        Assert.That(exception?.SqlState, Is.EqualTo(PostgresErrorCodes.InsufficientPrivilege));
    }

    // H9a y H11: las versiones del valor, la auditoría y las impresiones son de solo agregado (doc 03 §4 y §5).
    [TestCase("UPDATE result_value_version SET is_doubtful = true")]
    [TestCase("DELETE FROM result_value_version")]
    [TestCase("UPDATE audit_event SET action = 'x'")]
    [TestCase("UPDATE protocol_print SET version = 9")]
    [TestCase("DELETE FROM protocol_print")]
    [TestCase("DELETE FROM audit_event")]
    public void AppRole_CannotChangeEditsOrAudit(string sql)
    {
        PostgresException? exception = Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(DatabaseSetUp.Connections.App, sql));

        Assert.That(exception?.SqlState, Is.EqualTo(PostgresErrorCodes.InsufficientPrivilege));
    }

    [TestCase("DELETE FROM result_value_version")]
    [TestCase("DELETE FROM audit_event")]
    public async Task PurgeRole_CanDeleteEditsAndAudit(string sql)
    {
        int deleted = await ExecuteAsync(DatabaseSetUp.Connections.Purge, sql);

        Assert.That(deleted, Is.Zero);
    }

    [Test]
    public async Task AppRole_CanChangeOnlyTheActiveVariantAndTheDecimals()
    {
        int updated = await ExecuteAsync(DatabaseSetUp.Connections.App, "UPDATE test_mapping SET is_active = is_active, decimals = decimals WHERE test_code = '412'");

        Assert.That(updated, Is.EqualTo(1));
    }

    [Test]
    public void AppRole_CannotChangeTheSchema()
    {
        PostgresException? exception = Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(DatabaseSetUp.Connections.App, "CREATE TABLE intruder (id int)"));

        Assert.That(exception?.SqlState, Is.EqualTo(PostgresErrorCodes.InsufficientPrivilege));
    }

    [Test]
    public async Task AppRole_CanCloseAConnection()
    {
        int updated = await ExecuteAsync(
            DatabaseSetUp.Connections.App,
            "UPDATE device_connection SET closed_at = now(), close_reason = 'cierre remoto'");

        Assert.That(updated, Is.EqualTo(1));
    }

    [Test]
    public async Task PurgeRole_CanDeleteWhatWasReceived()
    {
        int deletedResults = await ExecuteAsync(DatabaseSetUp.Connections.Purge, "DELETE FROM received_result");
        int deletedMessages = await ExecuteAsync(DatabaseSetUp.Connections.Purge, "DELETE FROM raw_message");

        Assert.Multiple(() =>
        {
            Assert.That(deletedResults, Is.EqualTo(1));
            Assert.That(deletedMessages, Is.EqualTo(1));
        });
    }

    private static async Task<int> ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteNonQueryAsync();
    }
}
