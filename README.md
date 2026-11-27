# FIR Management System — v7 (Professional Build)

A complete, professional Police FIR Management web application: citizens file
complaints, officers review them and register FIRs, investigations are tracked
end-to-end, evidence is stored securely, and admins see live charts and reports.

Built on the verified v6 demo build (same auth, roles, design), extended to the
full 15-entity professional schema. **v6 is untouched** — this is a separate
copy under `solution-v7/`.

## What is in v7 (new vs v6)

- **15-entity database**: Users, CitizenProfiles, PoliceOfficers,
  PoliceStations, CrimeCategories, Complaints, FIRs, Investigations,
  InvestigationActivities, Suspects, Witnesses, Evidence, FIRStatusHistory,
  Notifications, AuditLogs — plus OTP_Codes, Sessions, FIR_Number_Seq,
  Complaint_Number_Seq. No cascade-delete on FIR / Investigation / Evidence
  (Restrict / No Action). Unique FIR numbers and complaint reference numbers.
- **Complaint workflow (the legal core)**: a citizen submits a complaint
  (optional suspect / witness info + evidence upload) and gets a reference
  number (CMP/2026/0001). An online complaint NEVER auto-becomes an FIR —
  only an officer or admin can click **Register FIR**, which creates the FIR,
  writes a status-history entry and notifies the citizen.
- **Investigation module**: an investigation is auto-created when a FIR is
  assigned to an officer; officers add timestamped activities (with officer
  identity), suspects, witnesses and evidence. Closing a FIR completes its
  investigation.
- **Evidence upload**: images + PDFs only, max 10 MB, executables rejected,
  GUID server filenames, stored under `App_Data/evidence` (outside `wwwroot`).
  Citizens can download only their own complaint evidence; investigation
  evidence is staff-only. Downloads are audit-logged.
- **Notifications**: bell in the navbar with an unread-count badge and a
  dropdown (latest 5) + a notifications page. Fires on: complaint submitted /
  reviewed, FIR registered / assigned, investigation activity / status change /
  completed, FIR closed.
- **Admin dashboard**: 8 real stat cards (Total FIRs, Citizens, Officers,
  Pending Complaints, Registered FIRs, Active / Completed Investigations,
  Closed Cases), recent activity feed, and Chart.js charts from real data
  (monthly FIR bar, crime-category pie, status doughnut). Reports page
  (monthly / crime category / station performance) + CSV export.
- **PDF + QR**: FIR acknowledgement receipt as a real PDF (QuestPDF) with
  header, FIR number, citizen / incident details, generation date and a QR
  code (QRCoder) linking to the public Track page. A print-optimised receipt
  view also exists. Public `/FIRs/Verify?firNumber=...` shows only FIR number,
  crime, station and status — no name, phone or address.
- **Citizen profiles**: registration now collects Address / City / State /
  PIN Code and stores a CitizenProfile row.
- **Audit logs**: admin officer / station changes, FIR registration, status
  changes, evidence downloads, complaint review / RegisterFIR — each with
  user, action, entity and IP address.

## Technology

- ASP.NET Core MVC (.NET 8), C#, Entity Framework Core 8
- Cookie authentication + PBKDF2-HMAC-SHA256 password hashing (100,000
  iterations); role-based authorization (`[Authorize(Roles=...)]`)
- Bootstrap 5.3.3 + FontAwesome 6.5.2 (CDN), Chart.js 4.4.1 (CDN),
  QuestPDF 2024.10.3, QRCoder 1.6.0
- Database: SQL Server (EF Core provider + Code First migration) with an
  **InMemory fallback** for running without SQL Server (see below)

## How to run (no SQL Server needed)

```powershell
# 1. Extract this folder, open FIRManagementSystem.sln in Visual Studio 2022
# 2. Press F5 (IIS Express) — or from a terminal:
dotnet run --project FIRManagementSystem
# 3. The browser opens at https://localhost:7xxx and shows the login page
```

The app runs on its EF Core **InMemory fallback** by default
(`Database:UseSqlServer = false` in `appsettings.json`). Data lives only while
the app runs and resets on restart. The admin account and the 3 Rajkot stations
and 10 crime categories are seeded automatically at startup.

## Demo login

| Role | Login |
|---|---|
| Admin (seed) | `admin@fir.local` / `Admin@123` (forced password change on first login) |

There are **no demo citizen or officer accounts and no sample FIRs or
complaints** — everything comes from real actions:

- **Citizens** register themselves (Register → OTP → Login). If Gmail is not
  configured, the OTP is shown on screen as a Demo OTP.
- **Officers** are created by the admin (Admin → Manage Officers → New
  Officer: name, email, password min 8 chars, badge no., station).

Demo flow (about 6 minutes): register a citizen → file a complaint (gets
CMP/2026/0001) → admin reviews it → admin creates an officer → officer
registers the FIR (gets FIR/2026/0001) → officer assigns + updates it →
citizen sees the update in My FIRs / Track. Full step-by-step demo script:
`FIR_User_Guide_v6.pdf` in the v6 folder covers the same flow for the older
build; the v7 flow is identical except complaints come first.

## SQL Server setup (real database)

### Honest note — read this first

**Live SQL Server connectivity was NOT verified for this build.** There is no
SQL Server on the build machine, and the demo laptop has SSMS only — the SQL
Server Express **engine** was never installed there. Everything below was
verified on the InMemory fallback only. The SQL script and the EF migration
were validated structurally (see Testing), but the app has never actually
connected to a live SQL Server. To verify it live:

1. Install the engine from https://aka.ms/sqlexpress (SQL Server Express —
   SSMS alone is not enough; the engine is the part that runs the database).
2. Run the script below, flip `Database:UseSqlServer` to `true`, restart the
   app, and repeat the demo flow.

### Option A — run the SQL script in SSMS

1. Install SQL Server Express, open SSMS, connect to `localhost\SQLEXPRESS`.
2. Open `FIRManagementSystem/Database/FIRManagementDB.sql` (File > Open >
   File...) and press F5. The script is idempotent: re-running it does not
   error and does not duplicate tables, indexes or seed rows.
3. It creates database `FIRManagementDB`, all 19 tables (PKs, FKs, unique and
   check constraints, indexes, defaults), and seeds only the 10 crime
   categories, the 3 Rajkot stations and the admin user
   (`admin@fir.local` / `Admin@123` — same PBKDF2 hash as the app seed).

### Option B — EF Core migration

```powershell
dotnet ef database update
```

with `Database:UseSqlServer = true` in `appsettings.json`. The migration
`Migrations/20261126173433_InitialCreate.cs` creates all 19 tables.

### Switching the app to SQL Server

In `FIRManagementSystem/appsettings.json`:

```json
"ConnectionStrings": {
  "Default": "Server=localhost\\SQLEXPRESS;Database=FIRManagementDB;Trusted_Connection=True;TrustServerCertificate=True"
},
"Database": { "UseSqlServer": true }
```

Set it back to `false` to return to the InMemory fallback. Never put a
password in the connection string — it uses Windows authentication
(`Trusted_Connection=True`).

### ER diagram

`Database/ER_Diagram.html` — self-contained SVG diagram of all 19 tables and
their relationships (open it in any browser, no internet needed).

## Project structure

```
solution-v7/
├── FIRManagementSystem.sln
├── Database/
│   └── ER_Diagram.html            # ER diagram (19 tables)
├── FIRManagementSystem/
│   ├── Program.cs                 # provider switch + seed (admin/stations/categories)
│   ├── appsettings.json           # connection string + Database:UseSqlServer flag
│   ├── Controllers/               # Account, Admin, Complaints, Evidence,
│   │                              # FIRs, Home, Notifications, Officer
│   ├── Models/ApplicationDbContext.cs  # 19 entities + Fluent API
│   ├── Services/                  # Email, OTP, Password, FirNumber,
│   │                              # ComplaintNumber, Evidence, Notification, Audit
│   ├── ViewModels/ViewModels.cs
│   ├── Views/                     # Account, Admin, Complaints, Evidence,
│   │                              # FIRs, Home, Notifications, Officer, Shared
│   ├── Migrations/                # 20261126173433_InitialCreate (+ snapshot)
│   ├── Database/FIRManagementDB.sql   # full SQL Server creation script
│   └── wwwroot/css/site.css + js/site.js
└── README.md                      # this file
```

## Testing (verified by the coordinator on the InMemory fallback)

Build: `dotnet build -c Release` — **0 warnings, 0 errors** (verified by me,
not just the implementation agent).

End-to-end curl test on a fresh InMemory instance (37 checks, all PASS —
my own script, `/tmp/verify_v7_mine.sh`):
TEST 1 citizen registers (Demo OTP) + logs in; TEST 2 complaint submitted
with PDF evidence → CMP/2026/0001 + notification; TEST 3 admin reviews →
Under Review; TEST 4 officer registers FIR → FIR/2026/0001, second
RegisterFIR blocked; TEST 5 admin creates officer (RJ-2001) + assigns FIR →
investigation auto-created (active); TEST 6 officer updates status + note;
TEST 7 activity + suspect + witness + investigation evidence added;
TEST 8 citizen sees the timeline / activity / suspect / witness, public
Track works and hides the phone; TEST 9 receipt PDF downloads (real
`%PDF-` file) + public Verify shows only permitted info; TEST 10 admin
reports + CSV export; TEST 11 citizen GET /Officer and /Admin → 302,
officer GET /Admin → 302; TEST 12 invalid complaint form rejected, `.exe`
upload rejected. Evidence rules: citizen downloads own complaint evidence
(200), blocked from investigation evidence (302); officer downloads both
(200). Closing the FIR completes the investigation and notifies the citizen
(unread count grew 3 → 7 across the flow).

Structural checks: `dotnet ef migrations script` generates 20 CREATE TABLE
(19 + `__EFMigrationsHistory`), 24× `ON DELETE NO ACTION`, 5 CHECK
constraints. English-only scan: 0 Hindi/Roman-Hindi hits. No dummy data:
0 hits for fake names in code or seed. v6 untouched: v6 zip md5 unchanged
(b63d3d70a68062ca2921a9cfb29f64f6), v6 folder still uses AppDbContext.

**Not verified live:** SQL Server connectivity (no engine on the build
machine); the navbar bell dropdown in a real browser (only its JSON
endpoints were curl-verified); the ER diagram in a live browser render
(structure verified well-formed only).

## Environment quirks (build machine)

- .NET SDK lives at `~/workspace/tools/dotnet` — prepend it to PATH and set
  `DOTNET_CLI_HOME=/tmp/dotnet-cli-home` for dotnet commands.
- `/tmp` is a 512 MB tmpfs and was 97% full — large NuGet restores fail
  there. Set `NUGET_PACKAGES=/home/hatch/.nuget/packages` for dotnet
  commands.
- `dotnet ef` needs the design-time override to scaffold against the
  InMemory default: `Database__UseSqlServer=true dotnet ef migrations ...`
  (no live server needed for scaffolding). The global tool lives at
  `~/.dotnet/tools/dotnet-ef` (8.0.0).
