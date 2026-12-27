IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Agencies (
        Id int IDENTITY PRIMARY KEY, Name nvarchar(120) NOT NULL UNIQUE,
        Contact nvarchar(160) NOT NULL
    );
    CREATE TABLE dbo.Users (
        Id int IDENTITY PRIMARY KEY, Name nvarchar(120) NOT NULL,
        Username nvarchar(80) NOT NULL UNIQUE, Role nvarchar(20) NOT NULL
            CHECK (Role IN ('SuperAdmin','Moderator','Agency','Agent','Buyer')),
        Salt binary(16) NOT NULL, PasswordHash binary(32) NOT NULL,
        AgencyId int NULL REFERENCES dbo.Agencies(Id),
        Enabled bit NOT NULL DEFAULT 1
    );
    CREATE TABLE dbo.Schemes (Id int IDENTITY PRIMARY KEY, Name nvarchar(120) NOT NULL UNIQUE);
    CREATE TABLE dbo.Phases (
        Id int IDENTITY PRIMARY KEY, SchemeId int NOT NULL REFERENCES dbo.Schemes(Id),
        Name nvarchar(120) NOT NULL, UNIQUE (SchemeId, Name)
    );
    CREATE TABLE dbo.Blocks (
        Id int IDENTITY PRIMARY KEY, PhaseId int NOT NULL REFERENCES dbo.Phases(Id),
        Name nvarchar(120) NOT NULL, UNIQUE (PhaseId, Name)
    );
    CREATE TABLE dbo.Properties (
        Id int IDENTITY PRIMARY KEY, OwnerId int NOT NULL REFERENCES dbo.Users(Id),
        BlockId int NOT NULL REFERENCES dbo.Blocks(Id), Title nvarchar(120) NOT NULL,
        PropertyType nvarchar(80) NOT NULL, SizeMarla decimal(12,2) NOT NULL CHECK (SizeMarla > 0),
        Price decimal(18,2) NOT NULL CHECK (Price >= 0), Description nvarchar(1000) NOT NULL,
        Archived bit NOT NULL DEFAULT 0
    );
    CREATE INDEX IX_Properties_Search ON dbo.Properties(BlockId, Archived, Price);
    CREATE TABLE dbo.Plans (
        Id int IDENTITY PRIMARY KEY, PropertyId int NOT NULL REFERENCES dbo.Properties(Id),
        Name nvarchar(120) NOT NULL, BasePrice decimal(18,2) NOT NULL CHECK (BasePrice >= 0),
        Charges decimal(18,2) NOT NULL CHECK (Charges >= 0),
        DownPayment decimal(18,2) NOT NULL,
        Installments int NOT NULL CHECK (Installments BETWEEN 1 AND 1200),
        Frequency nvarchar(30) NOT NULL,
        CONSTRAINT CK_Plans_DownPayment CHECK (DownPayment >= 0 AND DownPayment <= BasePrice + Charges)
    );
    CREATE TABLE dbo.Documents (
        Id int IDENTITY PRIMARY KEY, PropertyId int NOT NULL REFERENCES dbo.Properties(Id),
        Title nvarchar(120) NOT NULL, FileName nvarchar(255) NOT NULL,
        Content varbinary(max) NOT NULL, UploadedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Status nvarchar(20) NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending','Reviewed','Needs changes'))
    );
    CREATE TABLE dbo.Reviews (
        Id int IDENTITY PRIMARY KEY, DocumentId int NOT NULL REFERENCES dbo.Documents(Id),
        ReviewerId int NOT NULL REFERENCES dbo.Users(Id), Status nvarchar(20) NOT NULL
            CHECK (Status IN ('Pending','Reviewed','Needs changes')),
        Remarks nvarchar(1000) NOT NULL, ReviewedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE TABLE dbo.Updates (
        Id int IDENTITY PRIMARY KEY, BlockId int NOT NULL REFERENCES dbo.Blocks(Id),
        UpdateDate date NOT NULL, Facilities nvarchar(1000) NOT NULL,
        Possession nvarchar(120) NOT NULL, Source nvarchar(240) NOT NULL,
        UpdatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE TABLE dbo.Favourites (
        BuyerId int NOT NULL REFERENCES dbo.Users(Id), PropertyId int NOT NULL REFERENCES dbo.Properties(Id),
        PRIMARY KEY (BuyerId, PropertyId)
    );
    CREATE TABLE dbo.Inquiries (
        Id int IDENTITY PRIMARY KEY, BuyerId int NOT NULL REFERENCES dbo.Users(Id),
        PropertyId int NOT NULL REFERENCES dbo.Properties(Id), Message nvarchar(1000) NOT NULL,
        CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END;


IF COL_LENGTH('dbo.Properties', 'ListingPhoto') IS NULL
    ALTER TABLE dbo.Properties ADD ListingPhoto varbinary(max) NULL;
IF COL_LENGTH('dbo.Users', 'Email') IS NULL
    ALTER TABLE dbo.Users ADD Email nvarchar(254) NULL;
IF COL_LENGTH('dbo.Users', 'OtpSentAt') IS NULL
    ALTER TABLE dbo.Users ADD OtpSentAt datetime2 NULL;

IF OBJECT_ID('dbo.RegistrationOtpRequests', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RegistrationOtpRequests (
        Email nvarchar(254) NOT NULL PRIMARY KEY,
        LastSentAt datetime2 NOT NULL
    );
END;
