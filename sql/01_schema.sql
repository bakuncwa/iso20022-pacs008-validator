-- ISO 20022 pacs.008 validator: relational schema (README ERD).
-- SQL Server / Azure SQL. In Azure the database is provisioned by infra/, so skip the first batch.
IF DB_ID(N'Iso20022') IS NULL CREATE DATABASE Iso20022;
GO
USE Iso20022;
GO

CREATE TABLE dbo.RUN (
    RunId          NVARCHAR(64)  NOT NULL PRIMARY KEY,
    StartedAt      DATETIME2     NOT NULL,
    Seed           INT           NULL,
    MessageCount   INT           NOT NULL,
    ConsumerCount  INT           NOT NULL,
    CodeVersion    NVARCHAR(64)  NOT NULL,
    DurationMs     INT           NULL
);

-- MessageId is a surrogate key. MsgId is the pacs.008 field and is deliberately not unique:
-- R-DUP-01 has to be able to store duplicates it detects.
CREATE TABLE dbo.MESSAGE (
    MessageId        NVARCHAR(64)  NOT NULL PRIMARY KEY,
    RunId            NVARCHAR(64)  NOT NULL REFERENCES dbo.RUN (RunId),
    MsgId            NVARCHAR(35)  NULL,
    UETR             NVARCHAR(36)  NULL,
    EndToEndId       NVARCHAR(35)  NULL,
    Currency         NCHAR(3)      NULL,
    Amount           DECIMAL(18,5) NULL,
    ChargeBearer     NVARCHAR(4)   NULL,
    PurposeCode      NVARCHAR(35)  NULL,
    DebtorBIC        NVARCHAR(11)  NULL,
    CreditorBIC      NVARCHAR(11)  NULL,
    MaskedDebtorIBAN NVARCHAR(34)  NULL
);
CREATE INDEX IX_MESSAGE_RunId ON dbo.MESSAGE (RunId);

CREATE TABLE dbo.REQUIREMENT (
    RequirementId NVARCHAR(16)  NOT NULL PRIMARY KEY,
    FrReference   NVARCHAR(32)  NOT NULL,
    PersonaId     NVARCHAR(8)   NOT NULL,
    UserStory     NVARCHAR(400) NOT NULL,
    Priority      NVARCHAR(16)  NOT NULL
);

CREATE TABLE dbo.RULE_DEFINITION (
    RuleId        NVARCHAR(16)  NOT NULL PRIMARY KEY,
    Name          NVARCHAR(200) NOT NULL,
    Category      NVARCHAR(16)  NOT NULL,
    Severity      NVARCHAR(16)  NOT NULL,
    RequirementId NVARCHAR(16)  NULL REFERENCES dbo.REQUIREMENT (RequirementId)
);

-- TargetRuleId is NULL for DefectType = 'ANOMALY', which targets no rule.
CREATE TABLE dbo.INJECTED_DEFECT (
    DefectId     NVARCHAR(64)  NOT NULL PRIMARY KEY,
    MessageId    NVARCHAR(64)  NOT NULL REFERENCES dbo.MESSAGE (MessageId),
    DefectType   NVARCHAR(32)  NOT NULL,
    TargetRuleId NVARCHAR(16)  NULL REFERENCES dbo.RULE_DEFINITION (RuleId),
    XPath        NVARCHAR(400) NULL
);
CREATE INDEX IX_INJECTED_DEFECT_MessageId ON dbo.INJECTED_DEFECT (MessageId);

CREATE TABLE dbo.VALIDATION_RESULT (
    ResultId  NVARCHAR(64)   NOT NULL PRIMARY KEY,
    MessageId NVARCHAR(64)   NOT NULL REFERENCES dbo.MESSAGE (MessageId),
    RuleId    NVARCHAR(16)   NULL REFERENCES dbo.RULE_DEFINITION (RuleId),
    Outcome   NVARCHAR(16)   NOT NULL,
    XPath     NVARCHAR(400)  NULL,
    Detail    NVARCHAR(1000) NULL
);
CREATE INDEX IX_VALIDATION_RESULT_MessageId ON dbo.VALIDATION_RESULT (MessageId);

CREATE TABLE dbo.ANOMALY_SCORE (
    ScoreId      NVARCHAR(64) NOT NULL PRIMARY KEY,
    MessageId    NVARCHAR(64) NOT NULL UNIQUE REFERENCES dbo.MESSAGE (MessageId),
    ModelVersion NVARCHAR(32) NOT NULL,
    Score        FLOAT        NOT NULL,
    Flagged      BIT          NOT NULL
);

CREATE TABLE dbo.TEST_CASE (
    TestCaseId    NVARCHAR(16) NOT NULL PRIMARY KEY,
    RequirementId NVARCHAR(16) NOT NULL REFERENCES dbo.REQUIREMENT (RequirementId),
    Type          NVARCHAR(32) NOT NULL,
    Priority      NVARCHAR(16) NOT NULL
);

CREATE TABLE dbo.TEST_EXECUTION (
    ExecutionId NVARCHAR(64) NOT NULL PRIMARY KEY,
    TestCaseId  NVARCHAR(16) NOT NULL REFERENCES dbo.TEST_CASE (TestCaseId),
    RunAt       DATETIME2    NOT NULL,
    Result      NVARCHAR(16) NOT NULL,
    BuildId     NVARCHAR(64) NULL
);

CREATE TABLE dbo.DEFECT (
    BugId       NVARCHAR(16)  NOT NULL PRIMARY KEY,
    TestCaseId  NVARCHAR(16)  NOT NULL REFERENCES dbo.TEST_CASE (TestCaseId),
    ExecutionId NVARCHAR(64)  NULL REFERENCES dbo.TEST_EXECUTION (ExecutionId),
    Severity    NVARCHAR(16)  NOT NULL,
    Status      NVARCHAR(16)  NOT NULL
);

CREATE TABLE dbo.LOAD_TEST_RESULT (
    LoadResultId      NVARCHAR(64) NOT NULL PRIMARY KEY,
    TestCaseId        NVARCHAR(16) NOT NULL REFERENCES dbo.TEST_CASE (TestCaseId),
    Scenario          NVARCHAR(64) NOT NULL,
    RequestsPerSecond FLOAT        NULL,
    P50Ms             FLOAT        NULL,
    P95Ms             FLOAT        NULL,
    P99Ms             FLOAT        NULL,
    ErrorRate         FLOAT        NULL
);

CREATE TABLE dbo.SECURITY_FINDING (
    FindingId     NVARCHAR(64)  NOT NULL PRIMARY KEY,
    TestCaseId    NVARCHAR(16)  NOT NULL REFERENCES dbo.TEST_CASE (TestCaseId),
    ScanDate      DATE          NOT NULL,
    OwaspCategory NVARCHAR(64)  NOT NULL,
    Severity      NVARCHAR(16)  NOT NULL,
    Endpoint      NVARCHAR(200) NULL,
    Status        NVARCHAR(16)  NOT NULL
);

-- Gateway operations (merchant transaction export layout). ReferenceId: parent operation. Sales in Credit; RV/RF in Debit.
CREATE TABLE dbo.CARD_TRANSACTION (
    UniqueId                 NVARCHAR(32)  NOT NULL PRIMARY KEY,
    ShortId                  NVARCHAR(14)  NOT NULL UNIQUE,
    PaymentType              NCHAR(2)      NOT NULL CHECK (PaymentType IN (N'RI', N'3D', N'DB', N'PA', N'CP', N'RV', N'RF', N'RG', N'CF')),
    PaymentMethod            NCHAR(2)      NOT NULL CHECK (PaymentMethod IN (N'CC', N'DC', N'RM')),
    Mode                     NVARCHAR(16)  NOT NULL,
    RequestTimestamp         DATETIME2(0)  NOT NULL,
    TransactionId            NVARCHAR(64)  NULL,
    ChannelName              NVARCHAR(64)  NOT NULL,
    CustomerCountry          NCHAR(2)      NULL,
    AccountCountry           NCHAR(2)      NULL,
    AccountNumberLast4       NCHAR(4)      NULL CHECK (AccountNumberLast4 NOT LIKE N'%[^0-9]%'),
    ReturnCode               NCHAR(11)     NOT NULL,
    AccountHolder            NVARCHAR(128) NULL,
    Brand                    NVARCHAR(16)  NOT NULL,
    Debit                    DECIMAL(18,2) NULL CHECK (Debit >= 0),
    Credit                   DECIMAL(18,2) NULL CHECK (Credit >= 0),
    Currency                 NCHAR(3)      NULL,
    Result                   NCHAR(3)      NOT NULL CHECK (Result IN (N'ACK', N'NOK')),
    StatusCode               NCHAR(2)      NOT NULL,
    ReasonCode               NCHAR(2)      NOT NULL,
    Usage                    NVARCHAR(256) NULL,
    MerchantAccountId        NVARCHAR(32)  NOT NULL,
    Bin                      NCHAR(6)      NULL,
    Ip                       NVARCHAR(45)  NULL,
    IpCountry                NCHAR(2)      NULL,
    BulkId                   DATE          NOT NULL,
    Source                   NVARCHAR(16)  NOT NULL,
    ChannelId                NVARCHAR(32)  NOT NULL,
    ReferenceId              NVARCHAR(32)  NULL REFERENCES dbo.CARD_TRANSACTION (UniqueId),
    MerchantName             NVARCHAR(64)  NOT NULL,
    PspName                  NVARCHAR(32)  NOT NULL,
    Descriptor               NVARCHAR(128) NULL,
    MerchantAccountName      NVARCHAR(96)  NULL,
    ClearingInstituteName    NVARCHAR(64)  NULL,
    ClearingInstituteCountry NCHAR(2)      NULL,
    ClearingInstituteType    NVARCHAR(32)  NULL,
    MerchantId               NVARCHAR(32)  NOT NULL,
    ResultTimestamp          DATETIME2(0)  NULL,
    CVVResult                NCHAR(1)      NULL,
    ECI                      NCHAR(2)      NULL,
    CONSTRAINT CK_CARD_TRANSACTION_OneSide CHECK (Debit IS NULL OR Credit IS NULL),
    CONSTRAINT CK_CARD_TRANSACTION_ResultAfterRequest CHECK (ResultTimestamp IS NULL OR ResultTimestamp >= RequestTimestamp)
);
CREATE INDEX IX_CARD_TRANSACTION_ReferenceId ON dbo.CARD_TRANSACTION (ReferenceId);
CREATE INDEX IX_CARD_TRANSACTION_Merchant_Date ON dbo.CARD_TRANSACTION (MerchantId, BulkId);

-- Export rows that failed a guardrail (R-CRD-01..11); RawLine is the line as delivered.
CREATE TABLE dbo.CARD_TRANSACTION_QUARANTINE (
    LineNumber INT            NOT NULL PRIMARY KEY,
    UniqueId   NVARCHAR(32)   NULL,
    CheckId    NVARCHAR(16)   NOT NULL,
    Detail     NVARCHAR(256)  NOT NULL,
    RawLine    NVARCHAR(MAX)  NOT NULL
);

-- Ground truth for the anomaly models: synthetic scenario rows (outage, card testing, refund wave).
CREATE TABLE dbo.CARD_SCENARIO_LABEL (
    UniqueId   NVARCHAR(32) NOT NULL PRIMARY KEY REFERENCES dbo.CARD_TRANSACTION (UniqueId),
    ScenarioId NVARCHAR(32) NOT NULL
);

-- Model output per DB/PA row: PCA anomaly score and bank-decline probability.
CREATE TABLE dbo.CARD_TRANSACTION_SCORE (
    UniqueId               NVARCHAR(32) NOT NULL REFERENCES dbo.CARD_TRANSACTION (UniqueId),
    ModelVersion           NVARCHAR(32) NOT NULL,
    AnomalyScore           FLOAT        NOT NULL,
    AnomalyFlag            BIT          NOT NULL,
    BankDeclineProbability FLOAT        NOT NULL,
    CONSTRAINT PK_CARD_TRANSACTION_SCORE PRIMARY KEY (UniqueId, ModelVersion)
);

-- Merchant-day rate alerts: one-tailed binomial test against the baseline, with robust z.
CREATE TABLE dbo.CARD_MERCHANT_DAY_ALERT (
    MerchantName NVARCHAR(64) NOT NULL,
    Day          DATE         NOT NULL,
    Kind         NVARCHAR(16) NOT NULL CHECK (Kind IN (N'BANK_DECLINE', N'GATEWAY_ERROR')),
    Attempts     INT          NOT NULL,
    Failures     INT          NOT NULL,
    BaselineRate FLOAT        NOT NULL,
    PValue       FLOAT        NOT NULL,
    RobustZ      FLOAT        NOT NULL,
    CONSTRAINT PK_CARD_MERCHANT_DAY_ALERT PRIMARY KEY (MerchantName, Day, Kind)
);
GO

-- One pacs.008 per merchant, currency and week: NetAmount = DB + CP - RF. Joins dbo.MESSAGE on MsgId or UETR.
CREATE TABLE dbo.CARD_SETTLEMENT (
    MsgId            NVARCHAR(35)  NOT NULL PRIMARY KEY,
    EndToEndId       NVARCHAR(35)  NOT NULL UNIQUE,
    UETR             NVARCHAR(36)  NOT NULL UNIQUE,
    MerchantId       NVARCHAR(32)  NOT NULL,
    MerchantName     NVARCHAR(64)  NOT NULL,
    Currency         NCHAR(3)      NOT NULL,
    WindowStart      DATE          NOT NULL,
    WindowEnd        DATE          NOT NULL,
    SettlementDate   DATE          NOT NULL,
    CreationDateTime DATETIME2(0)  NOT NULL,
    SalesCount       INT           NOT NULL CHECK (SalesCount >= 0),
    SalesAmount      DECIMAL(18,2) NOT NULL CHECK (SalesAmount >= 0),
    CaptureCount     INT           NOT NULL CHECK (CaptureCount >= 0),
    CaptureAmount    DECIMAL(18,2) NOT NULL CHECK (CaptureAmount >= 0),
    RefundCount      INT           NOT NULL CHECK (RefundCount >= 0),
    RefundAmount     DECIMAL(18,2) NOT NULL CHECK (RefundAmount >= 0),
    NetAmount        DECIMAL(18,2) NOT NULL,
    DebtorAgentBic   NVARCHAR(11)  NOT NULL,
    CreditorAgentBic NVARCHAR(11)  NOT NULL,
    FileName         NVARCHAR(64)  NOT NULL,
    Status           NVARCHAR(8)   NOT NULL CHECK (Status IN (N'ACCEPTED', N'REJECTED')),
    FailureCodes     NVARCHAR(64)  NULL,
    CONSTRAINT CK_CARD_SETTLEMENT_Accepted CHECK (Status = N'REJECTED' OR (NetAmount > 0 AND FailureCodes IS NULL)),
    CONSTRAINT UQ_CARD_SETTLEMENT_Merchant UNIQUE (MerchantId, Currency, SettlementDate),
    CONSTRAINT CK_CARD_SETTLEMENT_Net CHECK (NetAmount = SalesAmount + CaptureAmount - RefundAmount),
    CONSTRAINT CK_CARD_SETTLEMENT_Window CHECK (WindowStart <= WindowEnd AND WindowEnd < SettlementDate),
    CONSTRAINT CK_CARD_SETTLEMENT_Agents CHECK (DebtorAgentBic <> CreditorAgentBic)
);

-- Transactions paid by each settlement; a transaction settles once.
CREATE TABLE dbo.CARD_SETTLEMENT_ITEM (
    MsgId    NVARCHAR(35) NOT NULL REFERENCES dbo.CARD_SETTLEMENT (MsgId),
    UniqueId NVARCHAR(32) NOT NULL UNIQUE REFERENCES dbo.CARD_TRANSACTION (UniqueId),
    CONSTRAINT PK_CARD_SETTLEMENT_ITEM PRIMARY KEY (MsgId, UniqueId)
);
GO
