using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserRequest.Models;
using UserRequest.Data;

namespace UserRequest.Controllers
{
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // INDEX
        // =========================================================
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            int id = userId.Value;

            var user = await _context.Users.FindAsync(id);

            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
            ViewBag.UserFullName = $"{user.FirstName} {user.FathersName} {user.GFatherName}";

            HttpContext.Session.SetString("BranchCode", user.BranchCode ?? "");
            HttpContext.Session.SetString("BranchName", user.BranchName ?? "");

            switch (user.SystemRole)
            {
                case SystemRole.BranchUser:
                    return await BranchUser();
                case SystemRole.BranchManager:
                    return await BranchManager();
                case SystemRole.District:
                    return await District();
                case SystemRole.HOIT_MB:
                    return await HOITMB();
                case SystemRole.HOIT_CBS:
                    return await HOITCBS();
                default:
                    return RedirectToAction("Login", "Account");
            }
        }

        // =========================================================
        // BRANCH USER DASHBOARD
        // =========================================================
        public async Task<IActionResult> BranchUser()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            int id = userId.Value;

            var user = await _context.Users.FindAsync(id);

            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";

            var requests = await _context.Requests
                .Where(r => r.RequesterId == id)
                .ToListAsync();

            ViewBag.TotalRequests = requests.Count;
            ViewBag.PendingRequests = requests.Count(r => r.Status == RequestStatus.Pending);
            ViewBag.ApprovedRequests = requests.Count(r => r.Status == RequestStatus.Approved);
            ViewBag.RejectedRequests = requests.Count(r => r.Status == RequestStatus.Rejected);

            var recentActivities = requests
                .OrderByDescending(r => r.CreatedAt)
                .Take(5)
                .Select(r => new
                {
                    r.RequestNumber,
                    Type = !string.IsNullOrEmpty(r.RequestTypes) ? r.RequestTypes : "Unknown",
                    r.Status,
                    Date = r.CreatedAt
                })
                .ToList();

            ViewBag.RecentActivities = recentActivities;

            return View("BranchUser");
        }

        // =========================================================
        // BRANCH MANAGER DASHBOARD
        // =========================================================
        public async Task<IActionResult> BranchManager()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            int id = userId.Value;

            var user = await _context.Users.FindAsync(id);

            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
            ViewBag.UserBranchCode = user.BranchCode;

            var pendingRequests = await _context.Requests
                .Include(r => r.Requester)
                .Where(r =>
                    r.CurrentLevel == SystemRole.BranchManager &&
                    r.Status == RequestStatus.Pending &&
                    r.BranchCode == user.BranchCode)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            ViewBag.PendingRequests = pendingRequests;
            ViewBag.PendingCount = pendingRequests.Count;

            var today = DateTime.Today;

            var branchRequestIds = await _context.Requests
                .Where(r => r.BranchCode == user.BranchCode)
                .Select(r => r.Id)
                .ToListAsync();

            ViewBag.ApprovedToday = await _context.RequestHistories
                .Where(h =>
                    h.Action == ActionType.Approved &&
                    h.ActionLevel == SystemRole.BranchManager &&
                    h.CreatedAt >= today &&
                    branchRequestIds.Contains(h.RequestId))
                .CountAsync();

            ViewBag.RejectedToday = await _context.RequestHistories
                .Where(h =>
                    h.Action == ActionType.Rejected &&
                    h.CreatedAt >= today &&
                    branchRequestIds.Contains(h.RequestId))
                .CountAsync();

            ViewBag.TotalRequests = await _context.Requests
                .CountAsync(r =>
                    r.CurrentLevel == SystemRole.BranchManager &&
                    r.BranchCode == user.BranchCode);

            return View("BranchManager");
        }

        // =========================================================
        // DISTRICT DASHBOARD
        // =========================================================
        public async Task<IActionResult> District()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            int id = userId.Value;

            var user = await _context.Users.FindAsync(id);

            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
            ViewBag.UserDistrictCode = user.DistrictCode;

            var pendingRequests = await _context.Requests
                .Include(r => r.Requester)
                .Where(r =>
                    r.CurrentLevel == SystemRole.District &&
                    r.Status == RequestStatus.Pending &&
                    r.DistrictCode == user.DistrictCode)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            ViewBag.PendingRequests = pendingRequests;
            ViewBag.PendingCount = pendingRequests.Count;

            var today = DateTime.Today;

            var districtRequestIds = await _context.Requests
                .Where(r => r.DistrictCode == user.DistrictCode)
                .Select(r => r.Id)
                .ToListAsync();

            ViewBag.ForwardedToday = await _context.RequestHistories
                .Where(h =>
                    h.Action == ActionType.Approved &&
                    h.ActionLevel == SystemRole.District &&
                    h.CreatedAt >= today &&
                    districtRequestIds.Contains(h.RequestId))
                .CountAsync();

            ViewBag.RejectedToday = await _context.RequestHistories
                .Where(h =>
                    h.Action == ActionType.Rejected &&
                    h.ActionLevel == SystemRole.District &&
                    h.CreatedAt >= today &&
                    districtRequestIds.Contains(h.RequestId))
                .CountAsync();

            ViewBag.TotalRequests = await _context.Requests
                .CountAsync(r =>
                    r.CurrentLevel == SystemRole.District &&
                    r.DistrictCode == user.DistrictCode);

            return View("District");
        }

      // =========================================================
// HOIT - MOBILE BANKING TEAM DASHBOARD (FULLY FIXED)
// =========================================================
public async Task<IActionResult> HOITMB()
{
    var userId = HttpContext.Session.GetInt32("UserId");

    if (!userId.HasValue)
    {
        return RedirectToAction("Login", "Account");
    }

    int id = userId.Value;

    var user = await _context.Users.FindAsync(id);

    if (user == null)
    {
        return RedirectToAction("Login", "Account");
    }

    ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
    ViewBag.Team = "Mobile Banking Team";
    ViewBag.SystemType = "MobileBanking";

    // Pending requests for HOIT_MB
    var pendingRequests = await _context.Requests
        .Include(r => r.Requester)
        .Where(r => r.CurrentLevel == SystemRole.HOIT_MB
                    && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved)
                    && r.SystemType == SystemType.MobileBanking)
        .OrderByDescending(r => r.CreatedAt)
        .ToListAsync();

    ViewBag.PendingRequests = pendingRequests;
    ViewBag.PendingCount = pendingRequests.Count;

    var today = DateTime.Today;

    // Get MB request IDs
    var mbRequestIds = await _context.Requests
        .Where(r => r.SystemType == SystemType.MobileBanking)
        .Select(r => r.Id)
        .ToListAsync();

    // Completed Today
    ViewBag.CompletedToday = await _context.Requests
        .CountAsync(r => r.CreatedAt >= today
                        && r.CurrentLevel == SystemRole.HOIT_MB
                        && r.SystemType == SystemType.MobileBanking
                        && r.Status == RequestStatus.Completed);

    // Rejected Today - Count from RequestHistories
    ViewBag.RejectedToday = await _context.RequestHistories
        .CountAsync(h => h.CreatedAt >= today
                        && h.Action == ActionType.Rejected
                        && h.ActionLevel == SystemRole.HOIT_MB
                        && mbRequestIds.Contains(h.RequestId));

    // Total Requests
    ViewBag.TotalRequests = await _context.Requests
        .CountAsync(r => r.CurrentLevel == SystemRole.HOIT_MB
                        && r.SystemType == SystemType.MobileBanking);

    ViewBag.TotalActiveUsers = await _context.Users
        .Where(u => u.IsActive)
        .CountAsync();

    return View("HOIT");
}

// =========================================================
// HOIT - CBS TEAM DASHBOARD (FULLY FIXED)
// =========================================================
public async Task<IActionResult> HOITCBS()
{
    var userId = HttpContext.Session.GetInt32("UserId");

    if (!userId.HasValue)
    {
        return RedirectToAction("Login", "Account");
    }

    int id = userId.Value;

    var user = await _context.Users.FindAsync(id);

    if (user == null)
    {
        return RedirectToAction("Login", "Account");
    }

    ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
    ViewBag.Team = "CBS Team";
    ViewBag.SystemType = "CBS";

    // Pending requests for HOIT_CBS
    var pendingRequests = await _context.Requests
        .Include(r => r.Requester)
        .Where(r => r.CurrentLevel == SystemRole.HOIT_CBS
                    && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved)
                    && r.SystemType == SystemType.CBS)
        .OrderByDescending(r => r.CreatedAt)
        .ToListAsync();

    ViewBag.PendingRequests = pendingRequests;
    ViewBag.PendingCount = pendingRequests.Count;

    var today = DateTime.Today;

    // Get CBS request IDs
    var cbsRequestIds = await _context.Requests
        .Where(r => r.SystemType == SystemType.CBS)
        .Select(r => r.Id)
        .ToListAsync();

    // Completed Today
    ViewBag.CompletedToday = await _context.Requests
        .CountAsync(r => r.CreatedAt >= today
                        && r.CurrentLevel == SystemRole.HOIT_CBS
                        && r.SystemType == SystemType.CBS
                        && r.Status == RequestStatus.Completed);

    // Rejected Today - Count from RequestHistories
    ViewBag.RejectedToday = await _context.RequestHistories
        .CountAsync(h => h.CreatedAt >= today
                        && h.Action == ActionType.Rejected
                        && h.ActionLevel == SystemRole.HOIT_CBS
                        && cbsRequestIds.Contains(h.RequestId));

    // Total Requests
    ViewBag.TotalRequests = await _context.Requests
        .CountAsync(r => r.CurrentLevel == SystemRole.HOIT_CBS
                        && r.SystemType == SystemType.CBS);

    ViewBag.TotalActiveUsers = await _context.Users
        .Where(u => u.IsActive)
        .CountAsync();

    return View("HOIT");
}

        // =========================================================
        // PROFILE
        // =========================================================
        public async Task<IActionResult> Profile()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users.FindAsync(userId.Value);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            return View(user);
        }

        [HttpPost]
        public async Task<IActionResult> Profile(User model)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users.FindAsync(userId.Value);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            user.FirstName = model.FirstName;
            user.FathersName = model.FathersName;
            user.GFatherName = model.GFatherName;
            user.PhoneNumber = model.PhoneNumber;
            user.BranchCode = model.BranchCode;
            user.BranchName = model.BranchName;
            user.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("UserFullName", $"{user.FirstName} {user.FathersName}");
            HttpContext.Session.SetString("BranchCode", user.BranchCode ?? "");
            HttpContext.Session.SetString("BranchName", user.BranchName ?? "");

            TempData["Success"] = "Profile updated successfully!";
            return RedirectToAction("Profile");
        }

        // =========================================================
        // REPORTS - Unified for All Roles
        // =========================================================
        public async Task<IActionResult> Reports()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users.FindAsync(userId.Value);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var userRole = user.SystemRole.ToString();
            List<Request> requests = new List<Request>();

            switch (user.SystemRole)
            {
                case SystemRole.BranchManager:
                    requests = await _context.Requests
                        .Where(r => r.BranchCode == user.BranchCode)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    ViewBag.ReportTitle = $"Branch Report - {user.BranchName} ({user.BranchCode})";
                    ViewBag.ReportSubtitle = "All requests from your branch";
                    ViewBag.RoleIcon = "fa-store";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                case SystemRole.District:
                    requests = await _context.Requests
                        .Where(r => r.DistrictCode == user.DistrictCode)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    ViewBag.ReportTitle = $"District Report - {user.DistrictName} ({user.DistrictCode})";
                    ViewBag.ReportSubtitle = "All requests from your district";
                    ViewBag.RoleIcon = "fa-building";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                case SystemRole.HOIT_MB:
                case SystemRole.HOIT_CBS:
                    requests = await _context.Requests
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    ViewBag.ReportTitle = "HOIT - System Report";
                    ViewBag.ReportSubtitle = "All requests from all districts";
                    ViewBag.RoleIcon = "fa-server";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                default:
                    TempData["Error"] = "You don't have permission to view reports.";
                    return RedirectToAction("Index", "Dashboard");
            }

            ViewBag.TotalRequests = requests.Count;
            ViewBag.PendingRequests = requests.Count(r => r.Status == RequestStatus.Pending);
            ViewBag.ApprovedRequests = requests.Count(r => r.Status == RequestStatus.Approved);
            ViewBag.RejectedRequests = requests.Count(r => r.Status == RequestStatus.Rejected);
            ViewBag.CompletedRequests = requests.Count(r => r.Status == RequestStatus.Completed);
            ViewBag.Requests = requests;
            ViewBag.UserRole = userRole;
            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";

            if (user.SystemRole == SystemRole.HOIT_MB || user.SystemRole == SystemRole.HOIT_CBS)
            {
                ViewBag.MobileBankingCount = requests.Count(r => r.SystemType == SystemType.MobileBanking);
                ViewBag.CBSCount = requests.Count(r => r.SystemType == SystemType.CBS);
                ViewBag.DistrictsCount = requests.Select(r => r.DistrictCode).Distinct().Count();
                ViewBag.BranchesCount = requests.Select(r => r.BranchCode).Distinct().Count();
                ViewBag.ShowExtraStats = true;
            }
            else if (user.SystemRole == SystemRole.District)
            {
                ViewBag.BranchesCount = requests.Select(r => r.BranchCode).Distinct().Count();
                ViewBag.ShowExtraStats = true;
            }
            else
            {
                ViewBag.ShowExtraStats = false;
            }

            return View("Reports");
        }

        // =========================================================
        // USER STATS
        // =========================================================
        public async Task<IActionResult> UserStats()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users.FindAsync(userId.Value);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var requests = await _context.Requests
                .Where(r => r.RequesterId == userId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            var totalRequests = requests.Count;
            var pendingRequests = requests.Count(r => r.Status == RequestStatus.Pending);
            var approvedRequests = requests.Count(r => r.Status == RequestStatus.Approved);
            var rejectedRequests = requests.Count(r => r.Status == RequestStatus.Rejected);
            var completedRequests = requests.Count(r => r.Status == RequestStatus.Completed);

            var newUserCount = requests.Count(r => r.RequestTypes.Contains("NewUser"));
            var roleChangeCount = requests.Count(r => r.RequestTypes.Contains("RoleChange"));
            var branchChangeCount = requests.Count(r => r.RequestTypes.Contains("BranchChange"));
            var mobileChangeCount = requests.Count(r => r.RequestTypes.Contains("MobileNumberChange"));
            var resetPinCount = requests.Count(r => r.RequestTypes.Contains("PasswordReset"));
            var lockUserCount = requests.Count(r => r.RequestTypes.Contains("LockUser"));
            var deactivateCount = requests.Count(r => r.RequestTypes.Contains("DeactivateUser"));
            var reactivateCount = requests.Count(r => r.RequestTypes.Contains("ReactivateUser"));

            var mbCount = requests.Count(r => r.SystemType == SystemType.MobileBanking);
            var cbsCount = requests.Count(r => r.SystemType == SystemType.CBS);

            var atBranchUser = requests.Count(r => r.CurrentLevel == SystemRole.BranchUser);
            var atBranchManager = requests.Count(r => r.CurrentLevel == SystemRole.BranchManager);
            var atDistrict = requests.Count(r => r.CurrentLevel == SystemRole.District);
            var atHOIT_MB = requests.Count(r => r.CurrentLevel == SystemRole.HOIT_MB);
            var atHOIT_CBS = requests.Count(r => r.CurrentLevel == SystemRole.HOIT_CBS);

            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
            ViewBag.UserFullName = $"{user.FirstName} {user.FathersName} {user.GFatherName}";
            ViewBag.BranchName = user.BranchName;
            ViewBag.BranchCode = user.BranchCode;

            ViewBag.TotalRequests = totalRequests;
            ViewBag.PendingRequests = pendingRequests;
            ViewBag.ApprovedRequests = approvedRequests;
            ViewBag.RejectedRequests = rejectedRequests;
            ViewBag.CompletedRequests = completedRequests;

            ViewBag.NewUserCount = newUserCount;
            ViewBag.RoleChangeCount = roleChangeCount;
            ViewBag.BranchChangeCount = branchChangeCount;
            ViewBag.MobileChangeCount = mobileChangeCount;
            ViewBag.ResetPinCount = resetPinCount;
            ViewBag.LockUserCount = lockUserCount;
            ViewBag.DeactivateCount = deactivateCount;
            ViewBag.ReactivateCount = reactivateCount;

            ViewBag.MobileBankingCount = mbCount;
            ViewBag.CBSCount = cbsCount;

            ViewBag.AtBranchUser = atBranchUser;
            ViewBag.AtBranchManager = atBranchManager;
            ViewBag.AtDistrict = atDistrict;
            ViewBag.AtHOIT_MB = atHOIT_MB;
            ViewBag.AtHOIT_CBS = atHOIT_CBS;

            ViewBag.Requests = requests;

            return View("UserStats");
        }
        // =========================================================
// USER MANAGEMENT - View All Users (HOIT_MB and HOIT_CBS only)
// =========================================================
public async Task<IActionResult> UserManagement()
{
    var userId = HttpContext.Session.GetInt32("UserId");
    if (userId == null)
    {
        return RedirectToAction("Login", "Account");
    }

    var currentUser = await _context.Users.FindAsync(userId.Value);
    if (currentUser == null)
    {
        return RedirectToAction("Login", "Account");
    }

    // Only HOIT_MB and HOIT_CBS can access
    if (currentUser.SystemRole != SystemRole.HOIT_MB &&
        currentUser.SystemRole != SystemRole.HOIT_CBS)
    {
        TempData["Error"] = "Access denied. HOIT team only.";
        return RedirectToAction("Index", "Dashboard");
    }

    var users = await _context.Users
        .OrderByDescending(u => u.CreatedAt)
        .ToListAsync();

    return View(users);
}

// =========================================================
// EDIT USER ROLES - GET
// =========================================================
[HttpGet]
public async Task<IActionResult> EditUserRoles(int id)
{
    var userId = HttpContext.Session.GetInt32("UserId");
    if (userId == null)
    {
        return RedirectToAction("Login", "Account");
    }

    var currentUser = await _context.Users.FindAsync(userId.Value);
    if (currentUser == null)
    {
        return RedirectToAction("Login", "Account");
    }

    if (currentUser.SystemRole != SystemRole.HOIT_MB &&
        currentUser.SystemRole != SystemRole.HOIT_CBS)
    {
        TempData["Error"] = "Access denied. HOIT team only.";
        return RedirectToAction("Index", "Dashboard");
    }

    var user = await _context.Users.FindAsync(id);
    if (user == null)
    {
        return NotFound();
    }

    return View(user);
}

// =========================================================
// EDIT USER ROLES - POST
// =========================================================
[HttpPost]
public async Task<IActionResult> EditUserRoles(int id, SystemRole systemRole, bool isActive)
{
    var userId = HttpContext.Session.GetInt32("UserId");
    if (userId == null)
    {
        return RedirectToAction("Login", "Account");
    }

    var currentUser = await _context.Users.FindAsync(userId.Value);
    if (currentUser == null || 
        (currentUser.SystemRole != SystemRole.HOIT_MB &&
         currentUser.SystemRole != SystemRole.HOIT_CBS))
    {
        TempData["Error"] = "Access denied.";
        return RedirectToAction("Index", "Dashboard");
    }

    var user = await _context.Users.FindAsync(id);
    if (user == null)
    {
        return NotFound();
    }

    user.SystemRole = systemRole;
    user.IsActive = isActive;
    user.UpdatedAt = DateTime.Now;

    await _context.SaveChangesAsync();

    TempData["Success"] = "User role updated successfully!";
    return RedirectToAction("UserManagement");
}
    }
    
}