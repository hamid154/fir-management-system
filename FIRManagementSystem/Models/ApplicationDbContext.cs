// =====================================================================
// FIR MANAGEMENT SYSTEM — EF Core Model Classes + DbContext (v7)
// .NET Technologies mini project (Sem V, Marwadi University)
// ---------------------------------------------------------------------
// v7 model: online complaints are reviewed by staff and only THEN become
// FIRs — a complaint NEVER auto-becomes an FIR. Investigations, suspects,
// witnesses, evidence, notifications and an audit log are tracked here.
// The same DbContext runs on EF Core InMemory (demo default) or SQL Server
// (Database:UseSqlServer = true in appsettings.json).
// =====================================================================

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Models;

// ---------------- POLICE STATIONS ----------------
[Table("PoliceStations")]
public class PoliceStation
{
    public int Id { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(150)]
    public string Area { get; set; } = "";

    [MaxLength(100)]
    public string City { get; set; } = "";

    [MaxLength(20)]
    public string Phone { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    // Navigation
    public ICollection<PoliceOfficer> Officers { get; set; } = new List<PoliceOfficer>();
}

// ---------------- USERS (citizen / officer / admin) ----------------
public class User
{
    public int Id { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(20)]
    public string Phone { get; set; } = "";

    // PBKDF2-SHA256 hex — NEVER store a plain password
    [MaxLength(200)]
    public string PasswordHash { get; set; } = "";

    [MaxLength(100)]
    public string Salt { get; set; } = "";

    // citizen | officer | admin
    [MaxLength(20)]
    public string Role { get; set; } = "citizen";

    public DateTime CreatedAt { get; set; }

    // Navigation
    public ICollection<FIR> FIRs { get; set; } = new List<FIR>();
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
    public CitizenProfile? CitizenProfile { get; set; }
    public PoliceOfficer? PoliceOfficer { get; set; }
    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}

// ---------------- CITIZEN PROFILE (1:1 with User) ----------------
public class CitizenProfile
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    [MaxLength(300)]
    public string Address { get; set; } = "";

    [MaxLength(100)]
    public string City { get; set; } = "";

    [MaxLength(100)]
    public string State { get; set; } = "";

    [MaxLength(10)]
    public string PINCode { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

// ---------------- POLICE OFFICERS (1:1 with User, role officer) ----------------
public class PoliceOfficer
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    [MaxLength(50)]
    public string BadgeNo { get; set; } = "";

    public int StationId { get; set; }
    public PoliceStation Station { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    // Navigation
    public ICollection<Investigation> Investigations { get; set; } = new List<Investigation>();
}

// ---------------- CRIME CATEGORIES ----------------
public class CrimeCategory
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string Description { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

// ---------------- OTP CODES (email OTP: register / reset) ----------------
public class OtpCode
{
    public int Id { get; set; }

    [MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(200)]
    public string CodeHash { get; set; } = "";   // SHA256 hex of the 6-digit OTP

    [MaxLength(20)]
    public string Purpose { get; set; } = "register";  // register | reset

    public DateTime ExpiresAt { get; set; }      // CreatedAt + 5 minute

    public int Attempts { get; set; }            // 5 wrong = invalid

    public bool Used { get; set; }

    public DateTime CreatedAt { get; set; }
}

// ---------------- SESSIONS (login token) ----------------
public class Session
{
    [Key]
    [MaxLength(100)]
    public string Token { get; set; } = "";      // random opaque token

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }      // CreatedAt + 30 days
}

// ---------------- COMPLAINTS (online complaint — reviewed before any FIR) ----------------
public class Complaint
{
    public int Id { get; set; }

    [MaxLength(30)]
    public string ReferenceNumber { get; set; } = "";  // CMP/2026/0001

    public int CitizenId { get; set; }
    public User Citizen { get; set; } = null!;

    public int CrimeCategoryId { get; set; }
    public CrimeCategory CrimeCategory { get; set; } = null!;

    public int? PoliceStationId { get; set; }
    public PoliceStation? PoliceStation { get; set; }

    public DateOnly IncidentDate { get; set; }

    [MaxLength(10)]
    public string IncidentTime { get; set; } = "";

    [MaxLength(250)]
    public string IncidentLocation { get; set; } = "";

    public string Description { get; set; } = "";   // NVARCHAR(MAX)

    // Optional free-text details from the form
    public string SuspectInfo { get; set; } = "";
    public string WitnessInfo { get; set; } = "";

    // Submitted | Under Review | FIR Registered | Rejected
    [MaxLength(20)]
    public string ReviewStatus { get; set; } = "Submitted";

    public DateTime SubmittedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation — the FIR created from this complaint (if any)
    public FIR? RegisteredFIR { get; set; }
    public ICollection<Evidence> Evidence { get; set; } = new List<Evidence>();
}

// ---------------- COMPLAINT NUMBER SEQUENCE (year-wise counter) ----------------
[Table("Complaint_Number_Seq")]
public class ComplaintNumberSeq
{
    [Key]
    public int Year { get; set; }

    public int LastNumber { get; set; }
}

// ---------------- FIRS ----------------
public class FIR
{
    public int Id { get; set; }

    [MaxLength(30)]
    public string FIRNumber { get; set; } = "";  // FIR/2026/0001

    // Owner citizen (legacy link — same citizen as CitizenId)
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    // Citizen who owns this FIR
    public int CitizenId { get; set; }
    public User Citizen { get; set; } = null!;

    // The complaint this FIR was registered from (null only for legacy rows)
    public int? ComplaintId { get; set; }
    public Complaint? Complaint { get; set; }

    public int? CrimeCategoryId { get; set; }
    public CrimeCategory? CrimeCategory { get; set; }

    public int? PoliceStationId { get; set; }
    public PoliceStation? PoliceStation { get; set; }

    public int? InvestigatingOfficerId { get; set; }
    public PoliceOfficer? InvestigatingOfficer { get; set; }

    [MaxLength(150)]
    public string ComplainantName { get; set; } = "";

    [MaxLength(20)]
    public string ComplainantPhone { get; set; } = "";

    [MaxLength(300)]
    public string ComplainantAddress { get; set; } = "";

    public DateOnly IncidentDate { get; set; }

    [MaxLength(10)]
    public string IncidentTime { get; set; } = "";

    [MaxLength(250)]
    public string Location { get; set; } = "";

    [MaxLength(150)]
    public string StationName { get; set; } = "";

    [MaxLength(100)]
    public string CrimeType { get; set; } = "";

    public string Description { get; set; } = "";   // NVARCHAR(MAX)

    // registered | investigation | chargesheet | closed
    [MaxLength(20)]
    public string Status { get; set; } = "registered";

    [MaxLength(150)]
    public string AssignedOfficer { get; set; } = "";

    public DateTime RegistrationDate { get; set; }
    public bool IsDeleted { get; set; }   // soft delete

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public ICollection<FIRStatusHistory> FIRStatusHistory { get; set; } = new List<FIRStatusHistory>();
    public ICollection<Suspect> Suspects { get; set; } = new List<Suspect>();
    public ICollection<Witness> Witnesses { get; set; } = new List<Witness>();
    public ICollection<Evidence> Evidence { get; set; } = new List<Evidence>();
    public ICollection<Investigation> Investigations { get; set; } = new List<Investigation>();
}

// ---------------- FIR STATUS HISTORY (live status timeline — replaces Case_Updates) ----------------
public class FIRStatusHistory
{
    public int Id { get; set; }

    public int FirId { get; set; }
    public FIR FIR { get; set; } = null!;

    [MaxLength(20)]
    public string PreviousStatus { get; set; } = "";

    [MaxLength(20)]
    public string NewStatus { get; set; } = "";

    [MaxLength(150)]
    public string UpdatedBy { get; set; } = "";

    public string Remarks { get; set; } = "";

    public DateTime UpdatedAt { get; set; }
}

// ---------------- INVESTIGATIONS ----------------
public class Investigation
{
    public int Id { get; set; }

    public int FIRId { get; set; }
    public FIR FIR { get; set; } = null!;

    public int OfficerId { get; set; }
    public PoliceOfficer Officer { get; set; } = null!;

    public DateTime StartDate { get; set; }

    // active | completed
    [MaxLength(20)]
    public string Status { get; set; } = "active";

    public string Findings { get; set; } = "";

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public ICollection<InvestigationActivity> Activities { get; set; } = new List<InvestigationActivity>();
    public ICollection<Evidence> Evidence { get; set; } = new List<Evidence>();
}

// ---------------- INVESTIGATION ACTIVITIES ----------------
public class InvestigationActivity
{
    public int Id { get; set; }

    public int InvestigationId { get; set; }
    public Investigation Investigation { get; set; } = null!;

    [MaxLength(100)]
    public string ActivityType { get; set; } = "";

    public string Notes { get; set; } = "";

    [MaxLength(150)]
    public string CreatedBy { get; set; } = "";   // officer name

    public DateTime CreatedAt { get; set; }
}

// ---------------- SUSPECTS (replaces Accused) ----------------
public class Suspect
{
    public int Id { get; set; }

    public int FIRId { get; set; }
    public FIR FIR { get; set; } = null!;

    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string Description { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

// ---------------- WITNESSES ----------------
public class Witness
{
    public int Id { get; set; }

    public int FIRId { get; set; }
    public FIR FIR { get; set; } = null!;

    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(20)]
    public string Phone { get; set; } = "";

    public string Statement { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

// ---------------- EVIDENCE ----------------
// FIRId is nullable: complaint evidence is uploaded before any FIR exists,
// so it links to the Complaint instead (ComplaintId). Investigation evidence
// links to both the FIR and the Investigation.
public class Evidence
{
    public int Id { get; set; }

    public int? FIRId { get; set; }
    public FIR? FIR { get; set; }

    public int? ComplaintId { get; set; }
    public Complaint? Complaint { get; set; }

    public int? InvestigationId { get; set; }
    public Investigation? Investigation { get; set; }

    [MaxLength(255)]
    public string FileName { get; set; } = "";

    [MaxLength(500)]
    public string StoredFilePath { get; set; } = "";   // GUID filename under App_Data/evidence

    [MaxLength(50)]
    public string FileType { get; set; } = "";         // extension, e.g. .pdf

    public long FileSize { get; set; }

    [MaxLength(1000)]
    public string Description { get; set; } = "";

    // complaint | investigation
    [MaxLength(20)]
    public string Category { get; set; } = "complaint";

    [MaxLength(150)]
    public string UploadedBy { get; set; } = "";

    public DateTime UploadedAt { get; set; }
}

// ---------------- NOTIFICATIONS ----------------
public class Notification
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    [MaxLength(200)]
    public string Title { get; set; } = "";

    public string Message { get; set; } = "";

    [MaxLength(500)]
    public string Link { get; set; } = "";

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; }
}

// ---------------- AUDIT LOG ----------------
public class AuditLog
{
    public int Id { get; set; }

    public int? UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(100)]
    public string Action { get; set; } = "";

    [MaxLength(100)]
    public string EntityName { get; set; } = "";

    [MaxLength(100)]
    public string EntityId { get; set; } = "";

    [MaxLength(50)]
    public string IPAddress { get; set; } = "";

    public DateTime Timestamp { get; set; }
}

// ---------------- FIR NUMBER SEQUENCE (year-wise counter) ----------------
[Table("FIR_Number_Seq")]
public class FIRNumberSeq
{
    [Key]
    public int Year { get; set; }

    public int LastNumber { get; set; }
}

// =====================================================================
// DB CONTEXT
// =====================================================================
public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<PoliceStation> PoliceStations => Set<PoliceStation>();
    public DbSet<User> Users => Set<User>();
    public DbSet<CitizenProfile> CitizenProfiles => Set<CitizenProfile>();
    public DbSet<PoliceOfficer> PoliceOfficers => Set<PoliceOfficer>();
    public DbSet<CrimeCategory> CrimeCategories => Set<CrimeCategory>();
    public DbSet<OtpCode> OTP_Codes => Set<OtpCode>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintNumberSeq> Complaint_Number_Seq => Set<ComplaintNumberSeq>();
    public DbSet<FIR> FIRs => Set<FIR>();
    public DbSet<FIRStatusHistory> FIRStatusHistory => Set<FIRStatusHistory>();
    public DbSet<Investigation> Investigations => Set<Investigation>();
    public DbSet<InvestigationActivity> InvestigationActivities => Set<InvestigationActivity>();
    public DbSet<Suspect> Suspects => Set<Suspect>();
    public DbSet<Witness> Witnesses => Set<Witness>();
    public DbSet<Evidence> Evidence => Set<Evidence>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<FIRNumberSeq> FIR_Number_Seq => Set<FIRNumberSeq>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // ---------- Unique indexes ----------
        mb.Entity<User>().HasIndex(u => u.Email).IsUnique();
        mb.Entity<PoliceStation>().HasIndex(s => s.Name).IsUnique();
        mb.Entity<CrimeCategory>().HasIndex(c => c.Name).IsUnique();
        mb.Entity<FIR>().HasIndex(f => f.FIRNumber).IsUnique();
        mb.Entity<Complaint>().HasIndex(c => c.ReferenceNumber).IsUnique();
        mb.Entity<PoliceOfficer>().HasIndex(o => o.BadgeNo).IsUnique();
        mb.Entity<CitizenProfile>().HasIndex(p => p.UserId).IsUnique();
        mb.Entity<PoliceOfficer>().HasIndex(o => o.UserId).IsUnique();

        // ---------- Check constraints ----------
        mb.Entity<User>().ToTable(t => t.HasCheckConstraint(
            "CK_Users_Role", "Role IN ('citizen','officer','admin')"));
        mb.Entity<FIR>().ToTable(t => t.HasCheckConstraint(
            "CK_FIRs_Status", "Status IN ('registered','investigation','chargesheet','closed')"));
        mb.Entity<OtpCode>().ToTable(t => t.HasCheckConstraint(
            "CK_OTP_Purpose", "Purpose IN ('register','reset')"));
        mb.Entity<Complaint>().ToTable(t => t.HasCheckConstraint(
            "CK_Complaints_ReviewStatus",
            "ReviewStatus IN ('Submitted','Under Review','FIR Registered','Rejected')"));
        mb.Entity<Investigation>().ToTable(t => t.HasCheckConstraint(
            "CK_Investigations_Status", "Status IN ('active','completed')"));

        // ---------- Relationships (Restrict everywhere on FIR / Investigation / Evidence) ----------
        // User 1:1 CitizenProfile
        mb.Entity<CitizenProfile>()
            .HasOne(p => p.User).WithOne(u => u.CitizenProfile)
            .HasForeignKey<CitizenProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        // User 1:1 PoliceOfficer
        mb.Entity<PoliceOfficer>()
            .HasOne(o => o.User).WithOne(u => u.PoliceOfficer)
            .HasForeignKey<PoliceOfficer>(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        // PoliceOfficer -> PoliceStation
        mb.Entity<PoliceOfficer>()
            .HasOne(o => o.Station).WithMany(s => s.Officers)
            .HasForeignKey(o => o.StationId)
            .OnDelete(DeleteBehavior.Restrict);
        // Complaint -> Citizen (User)
        mb.Entity<Complaint>()
            .HasOne(c => c.Citizen).WithMany(u => u.Complaints)
            .HasForeignKey(c => c.CitizenId)
            .OnDelete(DeleteBehavior.Restrict);
        // Complaint -> CrimeCategory
        mb.Entity<Complaint>()
            .HasOne(c => c.CrimeCategory).WithMany()
            .HasForeignKey(c => c.CrimeCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        // Complaint -> PoliceStation (optional)
        mb.Entity<Complaint>()
            .HasOne(c => c.PoliceStation).WithMany()
            .HasForeignKey(c => c.PoliceStationId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIR -> owner User (legacy link)
        mb.Entity<FIR>()
            .HasOne(f => f.User).WithMany(u => u.FIRs)
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIR -> Citizen (User)
        mb.Entity<FIR>()
            .HasOne(f => f.Citizen).WithMany()
            .HasForeignKey(f => f.CitizenId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIR -> Complaint (1:1, optional)
        mb.Entity<FIR>()
            .HasOne(f => f.Complaint).WithOne(c => c.RegisteredFIR)
            .HasForeignKey<FIR>(f => f.ComplaintId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIR -> CrimeCategory (optional)
        mb.Entity<FIR>()
            .HasOne(f => f.CrimeCategory).WithMany()
            .HasForeignKey(f => f.CrimeCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIR -> PoliceStation (optional)
        mb.Entity<FIR>()
            .HasOne(f => f.PoliceStation).WithMany()
            .HasForeignKey(f => f.PoliceStationId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIR -> InvestigatingOfficer (optional)
        mb.Entity<FIR>()
            .HasOne(f => f.InvestigatingOfficer).WithMany()
            .HasForeignKey(f => f.InvestigatingOfficerId)
            .OnDelete(DeleteBehavior.Restrict);
        // FIRStatusHistory -> FIR
        mb.Entity<FIRStatusHistory>()
            .HasOne(h => h.FIR).WithMany(f => f.FIRStatusHistory)
            .HasForeignKey(h => h.FirId)
            .OnDelete(DeleteBehavior.Restrict);
        // Investigation -> FIR
        mb.Entity<Investigation>()
            .HasOne(i => i.FIR).WithMany(f => f.Investigations)
            .HasForeignKey(i => i.FIRId)
            .OnDelete(DeleteBehavior.Restrict);
        // Investigation -> Officer
        mb.Entity<Investigation>()
            .HasOne(i => i.Officer).WithMany(o => o.Investigations)
            .HasForeignKey(i => i.OfficerId)
            .OnDelete(DeleteBehavior.Restrict);
        // InvestigationActivity -> Investigation
        mb.Entity<InvestigationActivity>()
            .HasOne(a => a.Investigation).WithMany(i => i.Activities)
            .HasForeignKey(a => a.InvestigationId)
            .OnDelete(DeleteBehavior.Restrict);
        // Suspect -> FIR
        mb.Entity<Suspect>()
            .HasOne(s => s.FIR).WithMany(f => f.Suspects)
            .HasForeignKey(s => s.FIRId)
            .OnDelete(DeleteBehavior.Restrict);
        // Witness -> FIR
        mb.Entity<Witness>()
            .HasOne(w => w.FIR).WithMany(f => f.Witnesses)
            .HasForeignKey(w => w.FIRId)
            .OnDelete(DeleteBehavior.Restrict);
        // Evidence -> FIR (optional), Complaint (optional), Investigation (optional)
        mb.Entity<Evidence>()
            .HasOne(e => e.FIR).WithMany(f => f.Evidence)
            .HasForeignKey(e => e.FIRId)
            .OnDelete(DeleteBehavior.Restrict);
        mb.Entity<Evidence>()
            .HasOne(e => e.Complaint).WithMany(c => c.Evidence)
            .HasForeignKey(e => e.ComplaintId)
            .OnDelete(DeleteBehavior.Restrict);
        mb.Entity<Evidence>()
            .HasOne(e => e.Investigation).WithMany(i => i.Evidence)
            .HasForeignKey(e => e.InvestigationId)
            .OnDelete(DeleteBehavior.Restrict);
        // Notification -> User
        mb.Entity<Notification>()
            .HasOne(n => n.User).WithMany(u => u.Notifications)
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        // AuditLog -> User (optional)
        mb.Entity<AuditLog>()
            .HasOne(a => a.User).WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        // Session -> User
        mb.Entity<Session>()
            .HasOne(s => s.User).WithMany(u => u.Sessions)
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // ---------- Query indexes ----------
        mb.Entity<FIR>().HasIndex(f => f.Status);
        mb.Entity<FIR>().HasIndex(f => f.StationName);
        mb.Entity<FIR>().HasIndex(f => f.CrimeType);
        mb.Entity<FIR>().HasIndex(f => f.UserId);
        mb.Entity<FIR>().HasIndex(f => f.CitizenId);
        mb.Entity<FIR>().HasIndex(f => f.IsDeleted);
        mb.Entity<Complaint>().HasIndex(c => c.CitizenId);
        mb.Entity<Complaint>().HasIndex(c => c.ReviewStatus);
        mb.Entity<FIRStatusHistory>().HasIndex(h => h.FirId);
        mb.Entity<Notification>().HasIndex(n => new { n.UserId, n.IsRead });
        mb.Entity<AuditLog>().HasIndex(a => a.Timestamp);
        mb.Entity<OtpCode>().HasIndex(o => o.Email);
        mb.Entity<Suspect>().HasIndex(s => s.FIRId);
        mb.Entity<Witness>().HasIndex(w => w.FIRId);
        mb.Entity<Evidence>().HasIndex(e => e.FIRId);
        mb.Entity<Investigation>().HasIndex(i => i.FIRId);
        mb.Entity<InvestigationActivity>().HasIndex(a => a.InvestigationId);

        // ---------- CreatedAt / UpdatedAt / Timestamp defaults (SQL Server) ----------
        // Ignored by the in-memory database — code sets these values explicitly.
        mb.Entity<PoliceStation>().Property(s => s.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<User>().Property(u => u.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<CitizenProfile>().Property(p => p.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<PoliceOfficer>().Property(o => o.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<CrimeCategory>().Property(c => c.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<OtpCode>().Property(o => o.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Session>().Property(s => s.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Complaint>().Property(c => c.SubmittedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Complaint>().Property(c => c.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<FIR>().Property(f => f.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<FIR>().Property(f => f.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<FIR>().Property(f => f.RegistrationDate).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<FIRStatusHistory>().Property(h => h.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Investigation>().Property(i => i.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Investigation>().Property(i => i.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<InvestigationActivity>().Property(a => a.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Suspect>().Property(s => s.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Witness>().Property(w => w.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Evidence>().Property(e => e.UploadedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<Notification>().Property(n => n.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        mb.Entity<AuditLog>().Property(a => a.Timestamp).HasDefaultValueSql("SYSUTCDATETIME()");
    }
}

/* =====================================================================
   REGISTER IN PROGRAM.CS:

   builder.Services.AddDbContext<ApplicationDbContext>(opt =>
       opt.UseInMemoryDatabase("FIRManagementDB"));   // demo default
   // or, with Database:UseSqlServer = true:
   // opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));

   NuGet packages: Microsoft.EntityFrameworkCore.InMemory,
   Microsoft.EntityFrameworkCore.SqlServer, Microsoft.EntityFrameworkCore.Design
   (Design is only needed for `dotnet ef migrations`).
   ===================================================================== */
