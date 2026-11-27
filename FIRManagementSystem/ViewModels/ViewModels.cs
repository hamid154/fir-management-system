// ViewModels — form data (with validation). These classes are only for the UI
// Database models are in Models/ApplicationDbContext.cs.
using System.ComponentModel.DataAnnotations;

namespace FIRManagementSystem.ViewModels;

// ---------------- ACCOUNT ----------------
public class RegisterVm
{
    [Required, MaxLength(150), Display(Name = "Full Name")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = "";

    [Required, Phone, MaxLength(20)]
    public string Phone { get; set; } = "";

    [Required, MaxLength(300), Display(Name = "Address")]
    public string Address { get; set; } = "";

    [Required, MaxLength(100), Display(Name = "City")]
    public string City { get; set; } = "";

    [Required, MaxLength(100), Display(Name = "State")]
    public string State { get; set; } = "";

    [Required, MaxLength(10), Display(Name = "PIN Code")]
    public string PINCode { get; set; } = "";

    [Required, MinLength(8), DataType(DataType.Password),
     Display(Name = "Password (min 8 characters)")]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password), Compare("Password"),
     Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginVm
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Remember me (30 days)")]
    public bool RememberMe { get; set; }
}

public class VerifyOtpVm
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    // "register" or "reset" — also comes from the session, stays hidden in the form
    public string Purpose { get; set; } = "register";

    [Required, StringLength(6, MinimumLength = 6),
     Display(Name = "6-digit OTP")]
    public string Code { get; set; } = "";
}

public class ForgotPasswordVm
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";
}

public class ResetPasswordVm
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, MinLength(8), DataType(DataType.Password),
     Display(Name = "New Password (min 8 characters)")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare("NewPassword"),
     Display(Name = "Confirm New Password")]
    public string ConfirmPassword { get; set; } = "";
}

public class ChangePasswordVm
{
    [Required, DataType(DataType.Password), Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = "";

    [Required, MinLength(8), DataType(DataType.Password),
     Display(Name = "New Password (min 8 characters)")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare("NewPassword"),
     Display(Name = "Confirm New Password")]
    public string ConfirmPassword { get; set; } = "";
}

// ---------------- COMPLAINT ----------------
public class ComplaintCreateVm
{
    [Required, DataType(DataType.Date), Display(Name = "Incident Date")]
    public DateOnly IncidentDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [MaxLength(10), Display(Name = "Incident Time (e.g. 10:30 PM)")]
    public string IncidentTime { get; set; } = "";

    [Required, MaxLength(250), Display(Name = "Incident Location")]
    public string IncidentLocation { get; set; } = "";

    [Required, Display(Name = "Police Station")]
    public int PoliceStationId { get; set; }

    [Required, Display(Name = "Crime Category")]
    public int CrimeCategoryId { get; set; }

    [Required, Display(Name = "Incident Description")]
    public string Description { get; set; } = "";

    [Display(Name = "Suspect Information (optional)")]
    public string? SuspectInfo { get; set; }

    [Display(Name = "Witness Information (optional)")]
    public string? WitnessInfo { get; set; }

    [Display(Name = "Evidence File — JPG, PNG or PDF, max 10 MB (optional)")]
    public IFormFile? EvidenceFile { get; set; }

    [MaxLength(1000), Display(Name = "Evidence Description (optional)")]
    public string? EvidenceDescription { get; set; }
}

public class ComplaintReviewVm
{
    public int ComplaintId { get; set; }

    [Required, Display(Name = "Review Status")]
    public string ReviewStatus { get; set; } = "Under Review";

    [Display(Name = "Review Note (optional)")]
    public string? Note { get; set; }
}

// ---------------- INVESTIGATION ----------------
public class InvestigationActivityVm
{
    public int InvestigationId { get; set; }

    [Required, MaxLength(100), Display(Name = "Activity Type")]
    public string ActivityType { get; set; } = "";

    [Required, Display(Name = "Notes")]
    public string Notes { get; set; } = "";
}

public class SuspectVm
{
    public int FirId { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(500), Display(Name = "Description (optional)")]
    public string? Description { get; set; }
}

public class WitnessVm
{
    public int FirId { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(20), Display(Name = "Phone (optional)")]
    public string? Phone { get; set; }

    [Required, Display(Name = "Statement")]
    public string Statement { get; set; } = "";
}

// ---------------- ADMIN DASHBOARD / REPORTS ----------------
public class AdminDashboardVm
{
    public int TotalFirs { get; set; }
    public int TotalCitizens { get; set; }
    public int TotalOfficers { get; set; }
    public int PendingComplaints { get; set; }
    public int RegisteredFirs { get; set; }
    public int ActiveInvestigations { get; set; }
    public int CompletedInvestigations { get; set; }
    public int ClosedCases { get; set; }

    // Chart data (JSON-ready)
    public List<string> MonthLabels { get; set; } = new();
    public List<int> MonthCounts { get; set; } = new();
    public List<string> CategoryLabels { get; set; } = new();
    public List<int> CategoryCounts { get; set; } = new();
    public List<string> StatusLabels { get; set; } = new();
    public List<int> StatusCounts { get; set; } = new();

    public List<NameCount> ByMonth { get; set; } = new();
    public List<NameCount> ByCategory { get; set; } = new();
    public List<NameCount> ByStation { get; set; } = new();

    public List<ActivityRow> RecentActivities { get; set; } = new();
}

public class ActivityRow
{
    public DateTime When { get; set; }
    public string Text { get; set; } = "";
    public string Link { get; set; } = "";
}

public class FirUpdateVm
{
    public int FirId { get; set; }

    [Required, Display(Name = "New Status")]
    public string Status { get; set; } = "investigation";

    [MaxLength(150), Display(Name = "Assigned Officer")]
    public string AssignedOfficer { get; set; } = "";

    [Required, Display(Name = "Investigation Note")]
    public string Note { get; set; } = "";
}

// ---------------- DASHBOARD ----------------
// This is what Home/Index gets — everything is computed from REAL DB data.
// If there is no FIR, all counts will be 0 and the view shows an honest empty state.
public class DashboardVm
{
    public int TotalFirs { get; set; }
    public int Registered { get; set; }
    public int UnderInvestigation { get; set; }
    public int ChargesheetFiled { get; set; }
    public int Closed { get; set; }
    public double ClearanceRate { get; set; }   // closed / total * 100

    // Breakdowns for charts / tables
    public List<NameCount> ByStatus { get; set; } = new();
    public List<NameCount> ByCrimeType { get; set; } = new();
    public List<NameCount> ByStation { get; set; } = new();
    public List<NameCount> ByMonth { get; set; } = new();   // "2026-11" -> count

    // Recent FIRs (latest 5) — for the dashboard table
    public List<FIRRow> RecentFirs { get; set; } = new();
}

public class NameCount
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
}

public class FIRRow
{
    public int Id { get; set; }
    public string FIRNumber { get; set; } = "";
    public string CrimeType { get; set; } = "";
    public string StationName { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
