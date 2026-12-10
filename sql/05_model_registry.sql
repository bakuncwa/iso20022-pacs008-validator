-- Model registry: versions, archived artifacts, evaluation metrics and the audit trail.
-- The client keeps the same tables in a local SQLite database (src/Iso20022.ModelRegistry);
-- this script is the Azure SQL form for a shared registry.

SET QUOTED_IDENTIFIER ON;  -- required for the filtered index (sqlcmd defaults to OFF)
GO
USE Iso20022;
GO

CREATE TABLE dbo.MODEL_VERSION (
    ModelVersion  NVARCHAR(32)   NOT NULL PRIMARY KEY,          -- e.g. sentiment-v3, card-v2
    ModelType     NVARCHAR(16)   NOT NULL,                      -- SENTIMENT | CARD
    VersionNumber INT            NOT NULL,
    ParentVersion NVARCHAR(32)   NULL REFERENCES dbo.MODEL_VERSION (ModelVersion),  -- warm-start source
    Algorithm     NVARCHAR(128)  NOT NULL,
    DataSource    NVARCHAR(256)  NOT NULL,
    DataSha256    CHAR(64)       NOT NULL,
    TrainRows     INT            NOT NULL,
    TestRows      INT            NOT NULL,
    Status        NVARCHAR(8)    NOT NULL CHECK (Status IN (N'ACTIVE', N'ARCHIVED')),
    CreatedAt     DATETIMEOFFSET NOT NULL,
    ArchivePath   NVARCHAR(512)  NOT NULL,
    Report        NVARCHAR(MAX)  NOT NULL,
    CONSTRAINT UQ_MODEL_VERSION_Number UNIQUE (ModelType, VersionNumber)
);

-- At most one active version per model type.
CREATE UNIQUE INDEX UX_MODEL_VERSION_Active ON dbo.MODEL_VERSION (ModelType) WHERE Status = N'ACTIVE';

CREATE TABLE dbo.MODEL_ARTIFACT (
    ModelVersion NVARCHAR(32)  NOT NULL REFERENCES dbo.MODEL_VERSION (ModelVersion),
    FileName     NVARCHAR(128) NOT NULL,
    Sha256       CHAR(64)      NOT NULL,
    Bytes        BIGINT        NOT NULL,
    CONSTRAINT PK_MODEL_ARTIFACT PRIMARY KEY (ModelVersion, FileName)
);

CREATE TABLE dbo.MODEL_EVALUATION (
    ModelVersion NVARCHAR(32) NOT NULL REFERENCES dbo.MODEL_VERSION (ModelVersion),
    Metric       NVARCHAR(64) NOT NULL,                         -- e.g. Accuracy, AUC, Anomaly.AUC
    Value        FLOAT        NULL,                             -- NULL where undefined
    CONSTRAINT PK_MODEL_EVALUATION PRIMARY KEY (ModelVersion, Metric)
);

-- Append-only.
CREATE TABLE dbo.MODEL_AUDIT_TRAIL (
    AuditId      BIGINT IDENTITY(1, 1) NOT NULL PRIMARY KEY,
    ModelVersion NVARCHAR(32)   NOT NULL REFERENCES dbo.MODEL_VERSION (ModelVersion),
    Action       NVARCHAR(16)   NOT NULL
        CHECK (Action IN (N'TRAIN', N'RETRAIN', N'RESET', N'RUN', N'REGISTER', N'ARCHIVE', N'ACTIVATE')),
    OccurredAt   DATETIMEOFFSET NOT NULL,
    Actor        NVARCHAR(128)  NOT NULL,
    Detail       NVARCHAR(512)  NOT NULL
);
GO
