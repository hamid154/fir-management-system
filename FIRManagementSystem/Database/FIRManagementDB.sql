/* ============================================================================
   FIR Management System - Database Script (v7)
   ----------------------------------------------------------------------------
   Purpose:
     Creates the FIRManagementDB database and all tables used by the
     FIR Management System ASP.NET Core MVC (.NET 8) + EF Core application,
     plus reference seed data (crime categories, police stations, admin user).

   How to run (SQL Server Management Studio - SSMS):
     1. Install SQL Server Express (or any SQL Server edition) and open SSMS.
     2. Connect to your instance (e.g. localhost\SQLEXPRESS).
     3. Open this file in SSMS (File > Open > File...).
     4. Press F5 (or click Execute) to run the whole script top to bottom.
     5. The script is idempotent: re-running it does NOT error and does NOT
        duplicate tables, indexes or seed rows (every object is guarded).

   Note on the InMemory fallback:
     The application verifies on its EF Core InMemory fallback when no SQL
     Server is present, so the app runs without this database. This script
     is for the real SQL Server deployment / demo environment.

   Admin login (seeded below):
     Email:    admin@fir.local
     Password: Admin@123
     The PasswordHash / Salt below are the PBKDF2-HMAC-SHA256 (100,000
     iterations) hash of "Admin@123" - do NOT invent or change the hash.
     Change the admin password on first login.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ----------------------------------------------------------------------------
   Create the database if it does not already exist.
   ---------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'FIRManagementDB')
BEGIN
    CREATE DATABASE FIRManagementDB;
END
GO

USE FIRManagementDB;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ============================================================================
   TABLES
   Created in dependency order so inline foreign keys always resolve.
   Every CREATE TABLE is guarded: re-running the script skips existing tables.
   ============================================================================ */

/* --- 1. Users -------------------------------------------------------------- */
IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        Id           INT IDENTITY(1,1) NOT NULL,
        Name         NVARCHAR(150) NOT NULL,
        Email        NVARCHAR(200) NOT NULL,
        Phone        NVARCHAR(20) NULL,
        PasswordHash NVARCHAR(200) NOT NULL,
        Salt         NVARCHAR(100) NOT NULL,
        Role         NVARCHAR(20) NOT NULL,
        CreatedAt    DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_Users_Email UNIQUE NONCLUSTERED (Email ASC),
        CONSTRAINT CK_Users_Role CHECK (Role IN ('citizen', 'officer', 'admin'))
    );
END
GO

/* --- 2. CitizenProfiles ---------------------------------------------------- */
IF OBJECT_ID('dbo.CitizenProfiles', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CitizenProfiles (
        Id        INT IDENTITY(1,1) NOT NULL,
        UserId    INT NOT NULL,
        Address   NVARCHAR(300) NULL,
        City      NVARCHAR(100) NULL,
        State     NVARCHAR(100) NULL,
        PINCode   NVARCHAR(10) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_CitizenProfiles PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_CitizenProfiles_UserId UNIQUE NONCLUSTERED (UserId ASC),
        CONSTRAINT FK_CitizenProfiles_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END
GO

/* --- 3. PoliceStations ----------------------------------------------------- */
IF OBJECT_ID('dbo.PoliceStations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PoliceStations (
        Id        INT IDENTITY(1,1) NOT NULL,
        Name      NVARCHAR(150) NOT NULL,
        Area      NVARCHAR(150) NULL,
        City      NVARCHAR(100) NULL,
        Phone     NVARCHAR(20) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_PoliceStations PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_PoliceStations_Name UNIQUE NONCLUSTERED (Name ASC)
    );
END
GO

/* --- 4. PoliceOfficers ----------------------------------------------------- */
IF OBJECT_ID('dbo.PoliceOfficers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PoliceOfficers (
        Id        INT IDENTITY(1,1) NOT NULL,
        UserId    INT NOT NULL,
        BadgeNo   NVARCHAR(50) NOT NULL,
        StationId INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_PoliceOfficers PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_PoliceOfficers_UserId UNIQUE NONCLUSTERED (UserId ASC),
        CONSTRAINT UQ_PoliceOfficers_BadgeNo UNIQUE NONCLUSTERED (BadgeNo ASC),
        CONSTRAINT FK_PoliceOfficers_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_PoliceOfficers_PoliceStations FOREIGN KEY (StationId)
            REFERENCES dbo.PoliceStations (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 5. CrimeCategories ---------------------------------------------------- */
IF OBJECT_ID('dbo.CrimeCategories', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CrimeCategories (
        Id          INT IDENTITY(1,1) NOT NULL,
        Name        NVARCHAR(100) NOT NULL,
        Description NVARCHAR(500) NULL,
        CreatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_CrimeCategories PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_CrimeCategories_Name UNIQUE NONCLUSTERED (Name ASC)
    );
END
GO

/* --- 6. Complaints --------------------------------------------------------- */
IF OBJECT_ID('dbo.Complaints', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Complaints (
        Id              INT IDENTITY(1,1) NOT NULL,
        ReferenceNumber NVARCHAR(30) NOT NULL,
        CitizenId       INT NOT NULL,
        CrimeCategoryId INT NOT NULL,
        IncidentDate    DATE NOT NULL,
        IncidentTime    NVARCHAR(10) NULL,
        IncidentLocation NVARCHAR(250) NOT NULL,
        Description     NVARCHAR(MAX) NOT NULL,
        SuspectInfo     NVARCHAR(MAX) NULL,
        WitnessInfo     NVARCHAR(MAX) NULL,
        ReviewStatus    NVARCHAR(20) NOT NULL DEFAULT 'Submitted',
        SubmittedAt     DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAt       DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Complaints PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_Complaints_ReferenceNumber UNIQUE NONCLUSTERED (ReferenceNumber ASC),
        CONSTRAINT CK_Complaints_ReviewStatus CHECK (ReviewStatus IN ('Submitted', 'Under Review', 'FIR Registered', 'Rejected')),
        CONSTRAINT FK_Complaints_Users FOREIGN KEY (CitizenId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_Complaints_CrimeCategories FOREIGN KEY (CrimeCategoryId)
            REFERENCES dbo.CrimeCategories (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 7. FIRs --------------------------------------------------------------- */
IF OBJECT_ID('dbo.FIRs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FIRs (
        Id                      INT IDENTITY(1,1) NOT NULL,
        FIRNumber               NVARCHAR(30) NOT NULL,
        ComplaintId             INT NULL,
        UserId                  INT NOT NULL,
        CitizenId               INT NOT NULL,
        PoliceStationId         INT NULL,
        CrimeCategoryId         INT NULL,
        InvestigatingOfficerId  INT NULL,
        ComplainantName         NVARCHAR(150) NOT NULL,
        ComplainantPhone        NVARCHAR(20) NOT NULL,
        ComplainantAddress      NVARCHAR(300) NULL,
        IncidentDate            DATE NOT NULL,
        IncidentTime            NVARCHAR(10) NULL,
        Location                NVARCHAR(250) NOT NULL,
        StationName             NVARCHAR(150) NOT NULL,
        CrimeType               NVARCHAR(100) NOT NULL,
        Description             NVARCHAR(MAX) NOT NULL,
        Status                  NVARCHAR(20) NOT NULL DEFAULT 'registered',
        AssignedOfficer         NVARCHAR(150) NULL,
        RegistrationDate        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        IsDeleted               BIT NOT NULL DEFAULT 0,
        CreatedAt               DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAt               DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_FIRs PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT UQ_FIRs_FIRNumber UNIQUE NONCLUSTERED (FIRNumber ASC),
        CONSTRAINT CK_FIRs_Status CHECK (Status IN ('registered', 'investigation', 'chargesheet', 'closed')),
        CONSTRAINT FK_FIRs_Complaints FOREIGN KEY (ComplaintId)
            REFERENCES dbo.Complaints (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_FIRs_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_FIRs_Citizen FOREIGN KEY (CitizenId)
            REFERENCES dbo.Users (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_FIRs_PoliceStations FOREIGN KEY (PoliceStationId)
            REFERENCES dbo.PoliceStations (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_FIRs_CrimeCategories FOREIGN KEY (CrimeCategoryId)
            REFERENCES dbo.CrimeCategories (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_FIRs_InvestigatingOfficer FOREIGN KEY (InvestigatingOfficerId)
            REFERENCES dbo.PoliceOfficers (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 8. Investigations ----------------------------------------------------- */
IF OBJECT_ID('dbo.Investigations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Investigations (
        Id        INT IDENTITY(1,1) NOT NULL,
        FIRId     INT NOT NULL,
        OfficerId INT NOT NULL,
        StartDate DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Status    NVARCHAR(20) NOT NULL DEFAULT 'active',
        Findings  NVARCHAR(MAX) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Investigations PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT CK_Investigations_Status CHECK (Status IN ('active', 'completed')),
        CONSTRAINT FK_Investigations_FIRs FOREIGN KEY (FIRId)
            REFERENCES dbo.FIRs (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_Investigations_PoliceOfficers FOREIGN KEY (OfficerId)
            REFERENCES dbo.PoliceOfficers (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 9. InvestigationActivities -------------------------------------------- */
IF OBJECT_ID('dbo.InvestigationActivities', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.InvestigationActivities (
        Id             INT IDENTITY(1,1) NOT NULL,
        InvestigationId INT NOT NULL,
        ActivityType   NVARCHAR(100) NOT NULL,
        Notes          NVARCHAR(MAX) NULL,
        CreatedBy      NVARCHAR(150) NULL,
        CreatedAt      DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_InvestigationActivities PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_InvestigationActivities_Investigations FOREIGN KEY (InvestigationId)
            REFERENCES dbo.Investigations (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 10. Suspects ---------------------------------------------------------- */
IF OBJECT_ID('dbo.Suspects', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Suspects (
        Id          INT IDENTITY(1,1) NOT NULL,
        FIRId       INT NOT NULL,
        Name        NVARCHAR(150) NOT NULL,
        Description NVARCHAR(500) NULL,
        CreatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Suspects PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_Suspects_FIRs FOREIGN KEY (FIRId)
            REFERENCES dbo.FIRs (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 11. Witnesses --------------------------------------------------------- */
IF OBJECT_ID('dbo.Witnesses', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Witnesses (
        Id        INT IDENTITY(1,1) NOT NULL,
        FIRId     INT NOT NULL,
        Name      NVARCHAR(150) NOT NULL,
        Phone     NVARCHAR(20) NULL,
        Statement NVARCHAR(MAX) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Witnesses PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_Witnesses_FIRs FOREIGN KEY (FIRId)
            REFERENCES dbo.FIRs (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 12. Evidence ---------------------------------------------------------- */
IF OBJECT_ID('dbo.Evidence', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Evidence (
        Id              INT IDENTITY(1,1) NOT NULL,
        FIRId           INT NOT NULL,
        InvestigationId INT NULL,
        FileName        NVARCHAR(255) NOT NULL,
        StoredFilePath  NVARCHAR(500) NOT NULL,
        FileType        NVARCHAR(100) NULL,
        FileSize        BIGINT NULL,
        Description     NVARCHAR(500) NULL,
        Category        NVARCHAR(20) NOT NULL DEFAULT 'complaint',
        UploadedBy      NVARCHAR(150) NULL,
        UploadedAt      DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Evidence PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT CK_Evidence_Category CHECK (Category IN ('complaint', 'investigation')),
        CONSTRAINT FK_Evidence_FIRs FOREIGN KEY (FIRId)
            REFERENCES dbo.FIRs (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_Evidence_Investigations FOREIGN KEY (InvestigationId)
            REFERENCES dbo.Investigations (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 13. FIRStatusHistory -------------------------------------------------- */
IF OBJECT_ID('dbo.FIRStatusHistory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FIRStatusHistory (
        Id             INT IDENTITY(1,1) NOT NULL,
        FIRId          INT NOT NULL,
        PreviousStatus NVARCHAR(20) NULL,
        NewStatus      NVARCHAR(20) NOT NULL,
        UpdatedBy      NVARCHAR(150) NULL,
        Remarks        NVARCHAR(MAX) NULL,
        UpdatedAt      DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_FIRStatusHistory PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_FIRStatusHistory_FIRs FOREIGN KEY (FIRId)
            REFERENCES dbo.FIRs (Id) ON DELETE NO ACTION
    );
END
GO

/* --- 14. Notifications ----------------------------------------------------- */
IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        Id        INT IDENTITY(1,1) NOT NULL,
        UserId    INT NOT NULL,
        Title     NVARCHAR(200) NOT NULL,
        Message   NVARCHAR(MAX) NULL,
        Link      NVARCHAR(300) NULL,
        IsRead    BIT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Notifications PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_Notifications_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END
GO

/* --- 15. AuditLogs --------------------------------------------------------- */
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        Id         INT IDENTITY(1,1) NOT NULL,
        UserId     INT NULL,
        Action     NVARCHAR(100) NOT NULL,
        EntityName NVARCHAR(100) NULL,
        EntityId   NVARCHAR(50) NULL,
        IPAddress  NVARCHAR(50) NULL,
        Timestamp  DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_AuditLogs PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT FK_AuditLogs_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE SET NULL
    );
END
GO

/* ============================================================================
   INFRA TABLES (kept from v6)
   ============================================================================ */

/* --- 16. OTP_Codes --------------------------------------------------------- */
IF OBJECT_ID('dbo.OTP_Codes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OTP_Codes (
        Id        INT IDENTITY(1,1) NOT NULL,
        Email     NVARCHAR(200) NOT NULL,
        CodeHash  NVARCHAR(200) NOT NULL,
        Purpose   NVARCHAR(20) NOT NULL,
        ExpiresAt DATETIME2 NOT NULL,
        Attempts  INT NOT NULL DEFAULT 0,
        Used      BIT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_OTP_Codes PRIMARY KEY CLUSTERED (Id ASC),
        CONSTRAINT CK_OTP_Codes_Purpose CHECK (Purpose IN ('register', 'reset'))
    );
END
GO

/* --- 17. Sessions ---------------------------------------------------------- */
IF OBJECT_ID('dbo.Sessions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Sessions (
        Token     NVARCHAR(100) NOT NULL,
        UserId    INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        ExpiresAt DATETIME2 NOT NULL,
        CONSTRAINT PK_Sessions PRIMARY KEY CLUSTERED (Token ASC),
        CONSTRAINT FK_Sessions_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END
GO

/* --- 18. FIR_Number_Seq ---------------------------------------------------- */
IF OBJECT_ID('dbo.FIR_Number_Seq', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FIR_Number_Seq (
        Year       INT NOT NULL,
        LastNumber INT NOT NULL DEFAULT 0,
        CONSTRAINT PK_FIR_Number_Seq PRIMARY KEY CLUSTERED (Year ASC)
    );
END
GO

/* --- 19. Complaint_Number_Seq ---------------------------------------------- */
IF OBJECT_ID('dbo.Complaint_Number_Seq', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Complaint_Number_Seq (
        Year       INT NOT NULL,
        LastNumber INT NOT NULL DEFAULT 0,
        CONSTRAINT PK_Complaint_Number_Seq PRIMARY KEY CLUSTERED (Year ASC)
    );
END
GO

/* ============================================================================
   INDEXES
   Every index is guarded: re-running the script skips existing indexes.
   ============================================================================ */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.FIRs') AND name = N'IX_FIRs_Status')
    CREATE NONCLUSTERED INDEX IX_FIRs_Status ON dbo.FIRs (Status ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.FIRs') AND name = N'IX_FIRs_StationName')
    CREATE NONCLUSTERED INDEX IX_FIRs_StationName ON dbo.FIRs (StationName ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.FIRs') AND name = N'IX_FIRs_CrimeType')
    CREATE NONCLUSTERED INDEX IX_FIRs_CrimeType ON dbo.FIRs (CrimeType ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.FIRs') AND name = N'IX_FIRs_UserId')
    CREATE NONCLUSTERED INDEX IX_FIRs_UserId ON dbo.FIRs (UserId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Complaints') AND name = N'IX_Complaints_CitizenId')
    CREATE NONCLUSTERED INDEX IX_Complaints_CitizenId ON dbo.Complaints (CitizenId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Complaints') AND name = N'IX_Complaints_ReviewStatus')
    CREATE NONCLUSTERED INDEX IX_Complaints_ReviewStatus ON dbo.Complaints (ReviewStatus ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.FIRStatusHistory') AND name = N'IX_FIRStatusHistory_FIRId')
    CREATE NONCLUSTERED INDEX IX_FIRStatusHistory_FIRId ON dbo.FIRStatusHistory (FIRId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Notifications') AND name = N'IX_Notifications_UserId_IsRead')
    CREATE NONCLUSTERED INDEX IX_Notifications_UserId_IsRead ON dbo.Notifications (UserId ASC, IsRead ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.AuditLogs') AND name = N'IX_AuditLogs_Timestamp')
    CREATE NONCLUSTERED INDEX IX_AuditLogs_Timestamp ON dbo.AuditLogs (Timestamp ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Evidence') AND name = N'IX_Evidence_FIRId')
    CREATE NONCLUSTERED INDEX IX_Evidence_FIRId ON dbo.Evidence (FIRId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Investigations') AND name = N'IX_Investigations_FIRId')
    CREATE NONCLUSTERED INDEX IX_Investigations_FIRId ON dbo.Investigations (FIRId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Suspects') AND name = N'IX_Suspects_FIRId')
    CREATE NONCLUSTERED INDEX IX_Suspects_FIRId ON dbo.Suspects (FIRId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Witnesses') AND name = N'IX_Witnesses_FIRId')
    CREATE NONCLUSTERED INDEX IX_Witnesses_FIRId ON dbo.Witnesses (FIRId ASC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.InvestigationActivities') AND name = N'IX_InvestigationActivities_InvestigationId')
    CREATE NONCLUSTERED INDEX IX_InvestigationActivities_InvestigationId ON dbo.InvestigationActivities (InvestigationId ASC);
GO

/* ============================================================================
   SEED DATA
   Hard rule: reference data ONLY. No fake citizens, officers, FIRs or
   complaints, and no invented person names anywhere in this script.
   Every seed row is guarded with IF NOT EXISTS.
   ============================================================================ */

/* --- Crime categories (10) ------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Theft')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Theft', N'Theft of property or belongings');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Robbery')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Robbery', N'Robbery involving force or threat');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Assault')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Assault', N'Physical assault or attack on a person');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Fraud')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Fraud', N'Fraud, cheating or financial deception');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Cyber Crime')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Cyber Crime', N'Online fraud, hacking or other cyber offences');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Harassment')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Harassment', N'Harassment, stalking or intimidation');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Burglary')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Burglary', N'Breaking and entering into a property');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Vehicle Theft')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Vehicle Theft', N'Theft of a motor vehicle');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Missing Person')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Missing Person', N'Report of a missing person');
IF NOT EXISTS (SELECT 1 FROM dbo.CrimeCategories WHERE Name = N'Other')
    INSERT INTO dbo.CrimeCategories (Name, Description) VALUES (N'Other', N'Other offence not listed above');
GO

/* --- Police stations (3, Rajkot) ------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.PoliceStations WHERE Name = N'Central Police Station')
    INSERT INTO dbo.PoliceStations (Name, Area, City, Phone)
    VALUES (N'Central Police Station', N'Kalawad Road', N'Rajkot', N'0281-2000001');
IF NOT EXISTS (SELECT 1 FROM dbo.PoliceStations WHERE Name = N'North Police Station')
    INSERT INTO dbo.PoliceStations (Name, Area, City, Phone)
    VALUES (N'North Police Station', N'University Road', N'Rajkot', N'0281-2000002');
IF NOT EXISTS (SELECT 1 FROM dbo.PoliceStations WHERE Name = N'South Police Station')
    INSERT INTO dbo.PoliceStations (Name, Area, City, Phone)
    VALUES (N'South Police Station', N'Gondal Road', N'Rajkot', N'0281-2000003');
GO

/* --- Admin user ONLY -------------------------------------------------------
   Password: Admin@123
   PasswordHash / Salt: PBKDF2-HMAC-SHA256, 100,000 iterations (as specified).
   Change the admin password on first login. No other user is seeded. */
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'admin@fir.local')
BEGIN
    INSERT INTO dbo.Users (Name, Email, Phone, PasswordHash, Salt, Role)
    VALUES (
        N'Administrator',
        N'admin@fir.local',
        N'9999999999',
        N'5a94b419da70d44b4d31c7b3c1b4a27e512e67e62ee0dbb907d0cedb4e0baeac',
        N'796affd58b595d32b984682e95a4e8a2',
        N'admin'
    );
END
GO

/* ============================================================================
   VERIFICATION
   Run after the script above: row counts per table, plus a check that the
   admin account exists. On a fresh database every data table except the
   seeded ones (CrimeCategories = 10, PoliceStations = 3, Users = 1) is 0.
   ============================================================================ */
SELECT N'Users' AS [Table], COUNT(*) AS [Rows] FROM dbo.Users
UNION ALL SELECT N'CitizenProfiles', COUNT(*) FROM dbo.CitizenProfiles
UNION ALL SELECT N'PoliceStations', COUNT(*) FROM dbo.PoliceStations
UNION ALL SELECT N'PoliceOfficers', COUNT(*) FROM dbo.PoliceOfficers
UNION ALL SELECT N'CrimeCategories', COUNT(*) FROM dbo.CrimeCategories
UNION ALL SELECT N'Complaints', COUNT(*) FROM dbo.Complaints
UNION ALL SELECT N'FIRs', COUNT(*) FROM dbo.FIRs
UNION ALL SELECT N'Investigations', COUNT(*) FROM dbo.Investigations
UNION ALL SELECT N'InvestigationActivities', COUNT(*) FROM dbo.InvestigationActivities
UNION ALL SELECT N'Suspects', COUNT(*) FROM dbo.Suspects
UNION ALL SELECT N'Witnesses', COUNT(*) FROM dbo.Witnesses
UNION ALL SELECT N'Evidence', COUNT(*) FROM dbo.Evidence
UNION ALL SELECT N'FIRStatusHistory', COUNT(*) FROM dbo.FIRStatusHistory
UNION ALL SELECT N'Notifications', COUNT(*) FROM dbo.Notifications
UNION ALL SELECT N'AuditLogs', COUNT(*) FROM dbo.AuditLogs
UNION ALL SELECT N'OTP_Codes', COUNT(*) FROM dbo.OTP_Codes
UNION ALL SELECT N'Sessions', COUNT(*) FROM dbo.Sessions
UNION ALL SELECT N'FIR_Number_Seq', COUNT(*) FROM dbo.FIR_Number_Seq
UNION ALL SELECT N'Complaint_Number_Seq', COUNT(*) FROM dbo.Complaint_Number_Seq
ORDER BY [Table];
GO

SELECT Id, Name, Email, Role, CreatedAt
FROM dbo.Users
WHERE Email = N'admin@fir.local';
GO

/* --- End of FIRManagementDB.sql (v7) --- */
