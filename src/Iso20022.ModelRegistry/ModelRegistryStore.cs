using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Iso20022.ModelRegistry;

/// <summary>One registered model version: lineage, data fingerprint, status and the report shown when it was produced.</summary>
/// <param name="ParentVersion">Version this one was warm-started from (retraining); null for a model trained from scratch.</param>
/// <param name="DataSha256">SHA-256 of the training data file, so two versions can be compared on the same data.</param>
public sealed record ModelVersionRecord(
    string ModelVersion,
    string ModelType,
    int VersionNumber,
    string? ParentVersion,
    string Algorithm,
    string DataSource,
    string DataSha256,
    int TrainRows,
    int TestRows,
    string Status,
    DateTimeOffset CreatedAt,
    string ArchivePath,
    string Report)
{
    public bool IsActive => Status == ModelStatus.Active;
}

/// <summary>An archived model file and its checksum.</summary>
public sealed record ModelArtifact(string ModelVersion, string FileName, string Sha256, long Bytes);

/// <summary>One row of the append-only audit trail.</summary>
public sealed record AuditEntry(long AuditId, string ModelVersion, string Action, DateTimeOffset OccurredAt, string Actor, string Detail);

/// <summary>A model to register: evaluation, report text and the files to archive.</summary>
public sealed record NewModelVersion(
    string ModelType,
    string Action,
    string? ParentVersion,
    string Algorithm,
    string DataFile,
    int TrainRows,
    int TestRows,
    IReadOnlyDictionary<string, double> Metrics,
    string Report,
    IReadOnlyList<string> ArtifactFiles,
    string Detail = "");

public static class ModelStatus
{
    public const string Active = "ACTIVE";
    public const string Archived = "ARCHIVED";
}

public static class AuditAction
{
    public const string Train = "TRAIN";
    public const string Retrain = "RETRAIN";
    public const string Reset = "RESET";
    public const string Run = "RUN";
    public const string Register = "REGISTER";
    public const string Archive = "ARCHIVE";
    public const string Activate = "ACTIVATE";
}

/// <summary>
/// Model versioning, archive and audit trail in a local SQLite database (a temporary store that mirrors
/// <c>sql/05_model_registry.sql</c>). Each registration archives the files under <c>archive/{ModelVersion}/</c>,
/// stores the evaluation metrics and moves the previous active version of the same type to ARCHIVED.
/// </summary>
/// <remarks>
/// One active version per model type. The audit trail is append-only; versions are never deleted.
/// Connections are not pooled so the database file is released after each call.
/// </remarks>
public sealed class ModelRegistryStore
{
    public const string DatabaseFileName = "model-registry.db";

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS MODEL_VERSION (
            ModelVersion  TEXT    NOT NULL PRIMARY KEY,
            ModelType     TEXT    NOT NULL,
            VersionNumber INTEGER NOT NULL,
            ParentVersion TEXT    NULL REFERENCES MODEL_VERSION (ModelVersion),
            Algorithm     TEXT    NOT NULL,
            DataSource    TEXT    NOT NULL,
            DataSha256    TEXT    NOT NULL,
            TrainRows     INTEGER NOT NULL,
            TestRows      INTEGER NOT NULL,
            Status        TEXT    NOT NULL CHECK (Status IN ('ACTIVE', 'ARCHIVED')),
            CreatedAt     TEXT    NOT NULL,
            ArchivePath   TEXT    NOT NULL,
            Report        TEXT    NOT NULL,
            UNIQUE (ModelType, VersionNumber)
        );
        CREATE UNIQUE INDEX IF NOT EXISTS UX_MODEL_VERSION_Active ON MODEL_VERSION (ModelType) WHERE Status = 'ACTIVE';
        CREATE TABLE IF NOT EXISTS MODEL_ARTIFACT (
            ModelVersion TEXT    NOT NULL REFERENCES MODEL_VERSION (ModelVersion),
            FileName     TEXT    NOT NULL,
            Sha256       TEXT    NOT NULL,
            Bytes        INTEGER NOT NULL,
            PRIMARY KEY (ModelVersion, FileName)
        );
        CREATE TABLE IF NOT EXISTS MODEL_EVALUATION (
            ModelVersion TEXT NOT NULL REFERENCES MODEL_VERSION (ModelVersion),
            Metric       TEXT NOT NULL,
            Value        REAL NULL,
            PRIMARY KEY (ModelVersion, Metric)
        );
        CREATE TABLE IF NOT EXISTS MODEL_AUDIT_TRAIL (
            AuditId      INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
            ModelVersion TEXT    NOT NULL REFERENCES MODEL_VERSION (ModelVersion),
            Action       TEXT    NOT NULL CHECK (Action IN ('TRAIN', 'RETRAIN', 'RESET', 'RUN', 'REGISTER', 'ARCHIVE', 'ACTIVATE')),
            OccurredAt   TEXT    NOT NULL,
            Actor        TEXT    NOT NULL,
            Detail       TEXT    NOT NULL
        );
        """;

    private const string VersionColumns =
        "ModelVersion, ModelType, VersionNumber, ParentVersion, Algorithm, DataSource, DataSha256, TrainRows, TestRows, Status, CreatedAt, ArchivePath, Report";

    private readonly string _connectionString;
    private readonly TimeProvider _clock;
    private readonly Lock _gate = new();

    /// <param name="directory">Folder for the database and the archive. Created if missing.</param>
    public ModelRegistryStore(string directory, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        Directory = Path.GetFullPath(directory);
        ArchiveDirectory = Path.Combine(Directory, "archive");
        DatabasePath = Path.Combine(Directory, DatabaseFileName);
        _clock = clock ?? TimeProvider.System;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();

        System.IO.Directory.CreateDirectory(ArchiveDirectory);
        using var connection = Open();
        Execute(connection, null, Schema);
    }

    public string Directory { get; }

    public string ArchiveDirectory { get; }

    public string DatabasePath { get; }

    /// <summary>Recorded in the audit trail as the actor.</summary>
    public string Actor { get; init; } = Environment.UserName;

    /// <summary>Archive the files, store the version with its metrics, archive the previous active version and audit both.</summary>
    public ModelVersionRecord Register(NewModelVersion model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.ModelType);

        lock (_gate)
        {
            using var connection = Open();
            var number = Convert.ToInt32(Scalar(connection, null,
                "SELECT COALESCE(MAX(VersionNumber), 0) + 1 FROM MODEL_VERSION WHERE ModelType = $type", ("$type", model.ModelType)),
                CultureInfo.InvariantCulture);
            var version = $"{model.ModelType.ToLowerInvariant()}-v{number}";
            var archive = Path.Combine(ArchiveDirectory, version);

            // Copy first: a failed copy leaves no row behind; a failed insert removes the copy.
            System.IO.Directory.CreateDirectory(archive);
            var artifacts = new List<ModelArtifact>();
            try
            {
                foreach (var file in model.ArtifactFiles)
                {
                    var target = Path.Combine(archive, Path.GetFileName(file));
                    File.Copy(file, target, overwrite: true);
                    artifacts.Add(new ModelArtifact(version, Path.GetFileName(file), Sha256(target), new FileInfo(target).Length));
                }

                using var transaction = connection.BeginTransaction();
                var now = _clock.GetUtcNow();
                ArchiveActive(connection, transaction, model.ModelType, now, $"superseded by {version}");

                Execute(connection, transaction,
                    $"INSERT INTO MODEL_VERSION ({VersionColumns}) VALUES ($v, $type, $n, $parent, $alg, $src, $sha, $train, $test, 'ACTIVE', $at, $path, $report)",
                    ("$v", version), ("$type", model.ModelType), ("$n", number), ("$parent", model.ParentVersion), ("$alg", model.Algorithm),
                    ("$src", Path.GetFileName(model.DataFile)), ("$sha", File.Exists(model.DataFile) ? Sha256(model.DataFile) : string.Empty),
                    ("$train", model.TrainRows), ("$test", model.TestRows), ("$at", Format(now)), ("$path", archive), ("$report", model.Report));

                foreach (var a in artifacts)
                {
                    Execute(connection, transaction, "INSERT INTO MODEL_ARTIFACT VALUES ($v, $f, $sha, $bytes)",
                        ("$v", version), ("$f", a.FileName), ("$sha", a.Sha256), ("$bytes", a.Bytes));
                }

                foreach (var (metric, value) in model.Metrics)
                {
                    Execute(connection, transaction, "INSERT INTO MODEL_EVALUATION VALUES ($v, $m, $value)",
                        ("$v", version), ("$m", metric), ("$value", double.IsFinite(value) ? value : null));
                }

                Audit(connection, transaction, version, model.Action, now, model.Detail);
                transaction.Commit();
            }
            catch
            {
                System.IO.Directory.Delete(archive, recursive: true);
                throw;
            }

            return Find(connection, version)!;
        }
    }

    /// <summary>Make an existing version active again (e.g. the original after a reset); the current one is archived.</summary>
    public ModelVersionRecord Activate(string modelVersion, string action, string detail = "")
    {
        lock (_gate)
        {
            using var connection = Open();
            var record = Find(connection, modelVersion) ?? throw new InvalidOperationException($"Unknown model version '{modelVersion}'.");
            if (record.IsActive)
            {
                return record;
            }

            using var transaction = connection.BeginTransaction();
            var now = _clock.GetUtcNow();
            ArchiveActive(connection, transaction, record.ModelType, now, $"{action.ToLowerInvariant()} to {modelVersion}", action);
            Execute(connection, transaction, "UPDATE MODEL_VERSION SET Status = 'ACTIVE' WHERE ModelVersion = $v", ("$v", modelVersion));
            Audit(connection, transaction, modelVersion, AuditAction.Activate, now, detail);
            transaction.Commit();
            return Find(connection, modelVersion)!;
        }
    }

    public ModelVersionRecord? GetActive(string modelType)
    {
        lock (_gate)
        {
            using var connection = Open();
            return Query(connection, $"SELECT {VersionColumns} FROM MODEL_VERSION WHERE ModelType = $type AND Status = 'ACTIVE'",
                ReadVersion, ("$type", modelType)).SingleOrDefault();
        }
    }

    public ModelVersionRecord? GetVersion(string modelVersion)
    {
        lock (_gate)
        {
            using var connection = Open();
            return Find(connection, modelVersion);
        }
    }

    /// <summary>All versions of a model type, newest first.</summary>
    public IReadOnlyList<ModelVersionRecord> GetVersions(string modelType)
    {
        lock (_gate)
        {
            using var connection = Open();
            return Query(connection, $"SELECT {VersionColumns} FROM MODEL_VERSION WHERE ModelType = $type ORDER BY VersionNumber DESC",
                ReadVersion, ("$type", modelType));
        }
    }

    /// <summary>Stored evaluation metrics; NaN where the metric was undefined.</summary>
    public IReadOnlyDictionary<string, double> GetMetrics(string modelVersion)
    {
        lock (_gate)
        {
            using var connection = Open();
            return Query(connection, "SELECT Metric, Value FROM MODEL_EVALUATION WHERE ModelVersion = $v", r =>
                    (Metric: r.GetString(0), Value: r.IsDBNull(1) ? double.NaN : r.GetDouble(1)), ("$v", modelVersion))
                .ToDictionary(x => x.Metric, x => x.Value, StringComparer.Ordinal);
        }
    }

    public IReadOnlyList<ModelArtifact> GetArtifacts(string modelVersion)
    {
        lock (_gate)
        {
            using var connection = Open();
            return Query(connection, "SELECT ModelVersion, FileName, Sha256, Bytes FROM MODEL_ARTIFACT WHERE ModelVersion = $v ORDER BY FileName",
                r => new ModelArtifact(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3)), ("$v", modelVersion));
        }
    }

    /// <summary>Audit entries of a model type, newest first.</summary>
    public IReadOnlyList<AuditEntry> GetAuditTrail(string modelType)
    {
        lock (_gate)
        {
            using var connection = Open();
            return Query(connection,
                """
                SELECT a.AuditId, a.ModelVersion, a.Action, a.OccurredAt, a.Actor, a.Detail
                FROM MODEL_AUDIT_TRAIL a JOIN MODEL_VERSION v ON v.ModelVersion = a.ModelVersion
                WHERE v.ModelType = $type ORDER BY a.AuditId DESC
                """,
                r => new AuditEntry(r.GetInt64(0), r.GetString(1), r.GetString(2), Parse(r.GetString(3)), r.GetString(4), r.GetString(5)),
                ("$type", modelType));
        }
    }

    /// <summary>Verify the archived files of a version against their stored checksums.</summary>
    public bool VerifyArchive(string modelVersion)
    {
        var record = GetVersion(modelVersion) ?? throw new InvalidOperationException($"Unknown model version '{modelVersion}'.");
        return GetArtifacts(modelVersion).All(a =>
        {
            var path = Path.Combine(record.ArchivePath, a.FileName);
            return File.Exists(path) && Sha256(path) == a.Sha256;
        });
    }

    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private void ArchiveActive(SqliteConnection connection, SqliteTransaction transaction, string modelType, DateTimeOffset now, string detail,
        string action = AuditAction.Archive)
    {
        var active = Query(connection, "SELECT ModelVersion FROM MODEL_VERSION WHERE ModelType = $type AND Status = 'ACTIVE'",
            r => r.GetString(0), transaction, ("$type", modelType));
        foreach (var version in active)
        {
            Execute(connection, transaction, "UPDATE MODEL_VERSION SET Status = 'ARCHIVED' WHERE ModelVersion = $v", ("$v", version));
            Audit(connection, transaction, version, action, now, detail);
        }
    }

    private void Audit(SqliteConnection connection, SqliteTransaction transaction, string version, string action, DateTimeOffset at, string detail) =>
        Execute(connection, transaction, "INSERT INTO MODEL_AUDIT_TRAIL (ModelVersion, Action, OccurredAt, Actor, Detail) VALUES ($v, $a, $at, $actor, $d)",
            ("$v", version), ("$a", action), ("$at", Format(at)), ("$actor", Actor), ("$d", detail));

    private static ModelVersionRecord? Find(SqliteConnection connection, string version) =>
        Query(connection, $"SELECT {VersionColumns} FROM MODEL_VERSION WHERE ModelVersion = $v", ReadVersion, ("$v", version)).SingleOrDefault();

    private static ModelVersionRecord ReadVersion(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetInt32(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6),
        r.GetInt32(7), r.GetInt32(8), r.GetString(9), Parse(r.GetString(10)), r.GetString(11), r.GetString(12));

    private static string Format(DateTimeOffset value) => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string, object?)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string, object?)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteScalar();
    }

    private static List<T> Query<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> read, params (string, object?)[] parameters) =>
        Query(connection, sql, read, null, parameters);

    private static List<T> Query<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> read, SqliteTransaction? transaction,
        params (string, object?)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }
}
