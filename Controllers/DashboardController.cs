using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserRequest.Models;
using UserRequest.Models.ViewModels;
using UserRequest.Data;

namespace UserRequest.Controllers
{
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const int PageSize = 10;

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
                case SystemRole.HOIT_SYS:
                    return await PrivilegedAccessDashboard(SystemRole.HOIT_SYS);
                case SystemRole.Admin:
                    return await AdminDashboard();
                default:
                    return RedirectToAction("Login", "Account");
            }
        }

        [HttpGet]
        public async Task<IActionResult> AdminDashboard()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.FindAsync(userId.Value);
            if (currentUser?.SystemRole != SystemRole.Admin || !currentUser.IsActive)
            {
                TempData["Error"] = "Access denied. Admin role required.";
                return RedirectToAction("Index");
            }

            ViewBag.TotalUsers = await _context.Users.CountAsync();
            ViewBag.TotalBranches = await _context.Branches.CountAsync();
            ViewBag.MappedBranches = await _context.Branches.CountAsync(branch =>
                branch.DistrictCode != null && branch.DistrictCode != "");
            ViewBag.TotalDistricts = await _context.Branches
                .Where(branch => branch.DistrictCode != null && branch.DistrictCode != "")
                .Select(branch => branch.DistrictCode)
                .Distinct()
                .CountAsync();

            return View("AdminDashboard");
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

            if (user.SystemRole != SystemRole.District)
            {
                return RedirectToAction("Index");
            }

            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
            ViewBag.UserDistrictCode = user.DistrictCode;

            var pendingRequests = await GetRequestsForDistrict(user.DistrictCode)
                .Include(r => r.Requester)
                .Where(r =>
                    r.CurrentLevel == SystemRole.District &&
                    (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved))
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            ViewBag.PendingRequests = pendingRequests;
            ViewBag.PendingCount = pendingRequests.Count;

            var today = DateTime.Today;

            var districtRequestIds = await GetRequestsForDistrict(user.DistrictCode)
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

            ViewBag.TotalRequests = await GetRequestsForDistrict(user.DistrictCode)
                .CountAsync(r =>
                    r.CurrentLevel == SystemRole.District);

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
    if (user.SystemRole != SystemRole.HOIT_MB)
    {
        return RedirectToAction("Index");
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
    if (user.SystemRole != SystemRole.HOIT_CBS)
    {
        return RedirectToAction("Index");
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

private async Task<IActionResult> PrivilegedAccessDashboard(SystemRole reviewerRole)
{
    var userId = HttpContext.Session.GetInt32("UserId");
    if (!userId.HasValue)
    {
        return RedirectToAction("Login", "Account");
    }

    var user = await _context.Users.FindAsync(userId.Value);
    if (user == null)
    {
        return RedirectToAction("Login", "Account");
    }
    if (user.SystemRole != reviewerRole)
    {
        return RedirectToAction("Index");
    }

    var pendingRequests = await _context.Requests
        .Include(r => r.Requester)
        .Where(r =>
            r.CurrentLevel == reviewerRole &&
            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
            r.SystemType == SystemType.PrivilegedAccess)
        .OrderByDescending(r => r.CreatedAt)
        .ToListAsync();

    ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
    ViewBag.Team = "HOIT_SYS";
    ViewBag.TeamDescription = "Final approval authority for assigned privileged access requests";
    ViewBag.SystemType = "PrivilegedAccess";
    ViewBag.PendingRequests = pendingRequests;
    ViewBag.PendingCount = pendingRequests.Count;
    ViewBag.CompletedToday = await _context.Requests.CountAsync(r =>
        r.CurrentLevel == reviewerRole &&
        r.SystemType == SystemType.PrivilegedAccess &&
        r.Status == RequestStatus.Completed &&
        r.CreatedAt >= DateTime.Today);
    ViewBag.RejectedToday = await _context.RequestHistories.CountAsync(h =>
        h.ActionLevel == reviewerRole &&
        h.Action == ActionType.Rejected &&
        h.CreatedAt >= DateTime.Today);
    ViewBag.TotalRequests = await _context.Requests.CountAsync(r =>
        r.CurrentLevel == reviewerRole &&
        r.SystemType == SystemType.PrivilegedAccess);
    ViewBag.TotalActiveUsers = await _context.Users.CountAsync(u => u.IsActive);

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

        [ValidateAntiForgeryToken]
        [HttpPost]
        public async Task<IActionResult> Profile(ProfileEditViewModel model)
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

            if (!ModelState.IsValid)
            {
                user.FirstName = model.FirstName;
                user.FathersName = model.FathersName;
                user.GFatherName = model.GFatherName;
                user.Email = model.Email;
                user.PhoneNumber = model.PhoneNumber;
                return View(user);
            }

            var email = model.Email.Trim();
            var emailAlreadyInUse = await _context.Users.AnyAsync(account =>
                account.Id != user.Id &&
                account.Email.ToLower() == email.ToLower());

            if (emailAlreadyInUse)
            {
                ModelState.AddModelError(nameof(model.Email), "This email address is already in use.");
                user.FirstName = model.FirstName;
                user.FathersName = model.FathersName;
                user.GFatherName = model.GFatherName;
                user.Email = email;
                user.PhoneNumber = model.PhoneNumber;
                return View(user);
            }

            user.FirstName = model.FirstName;
            user.FathersName = model.FathersName;
            user.GFatherName = model.GFatherName;
            user.Email = email;
            user.PhoneNumber = model.PhoneNumber;
            user.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("UserFullName", $"{user.FirstName} {user.FathersName}");
            HttpContext.Session.SetString("UserEmail", user.Email);

            TempData["Success"] = "Profile updated successfully!";
            return RedirectToAction("Profile");
        }

        // =========================================================
        // REPORTS - Unified for All Roles
        // =========================================================
        public async Task<IActionResult> Reports(
            int page = 1,
            string? searchTerm = null)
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
            IQueryable<Request> requestsQuery = _context.Requests;

            switch (user.SystemRole)
            {
                case SystemRole.BranchManager:
                    requestsQuery = requestsQuery.Where(r => r.BranchCode == user.BranchCode);
                    ViewBag.ReportTitle = $"Branch Report - {user.BranchName} ({user.BranchCode})";
                    ViewBag.ReportSubtitle = "All requests from your branch";
                    ViewBag.RoleIcon = "fa-store";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                case SystemRole.District:
                    requestsQuery = GetRequestsForDistrict(user.DistrictCode);
                    ViewBag.ReportTitle = $"District Report - {user.DistrictName} ({user.DistrictCode})";
                    ViewBag.ReportSubtitle = "All requests from your district";
                    ViewBag.RoleIcon = "fa-building";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                case SystemRole.HOIT_MB:
                case SystemRole.HOIT_CBS:
                    ViewBag.ReportTitle = "HOIT - System Report";
                    ViewBag.ReportSubtitle = "All requests from all districts";
                    ViewBag.RoleIcon = "fa-server";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                case SystemRole.HOIT_SYS:
                    requestsQuery = requestsQuery.Where(r =>
                            r.SystemType == SystemType.PrivilegedAccess &&
                            r.CurrentLevel == user.SystemRole);
                    ViewBag.ReportTitle = $"Privileged Access Report - {user.SystemRole}";
                    ViewBag.ReportSubtitle = "Privileged access requests assigned to your team";
                    ViewBag.RoleIcon = "fa-user-shield";
                    ViewBag.HeaderColor = "bg-secondary";
                    break;

                default:
                    TempData["Error"] = "You don't have permission to view reports.";
                    return RedirectToAction("Index", "Dashboard");
            }

            var reportRequestsQuery = requestsQuery;
            var totalRequests = await reportRequestsQuery.CountAsync();

            searchTerm = searchTerm?.Trim();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                foreach (var term in searchTerm.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var hasRequestStatus = Enum.TryParse<RequestStatus>(term, true, out var requestStatus) &&
                        Enum.IsDefined(typeof(RequestStatus), requestStatus);
                    var hasApprovalLevel = Enum.TryParse<SystemRole>(term, true, out var approvalLevel) &&
                        Enum.IsDefined(typeof(SystemRole), approvalLevel);
                    var hasSystemType = Enum.TryParse<SystemType>(term, true, out var systemType) &&
                        Enum.IsDefined(typeof(SystemType), systemType);
                    var hasAccessType = Enum.TryParse<AccessType>(term, true, out var accessType) &&
                        Enum.IsDefined(typeof(AccessType), accessType);

                    requestsQuery = requestsQuery.Where(r =>
                        r.RequestNumber.Contains(term) ||
                        r.FirstName.Contains(term) ||
                        r.FathersName.Contains(term) ||
                        r.GFatherName.Contains(term) ||
                        r.EmployeeId.Contains(term) ||
                        r.PhoneNumber.Contains(term) ||
                        r.BranchCode.Contains(term) ||
                        r.BranchName.Contains(term) ||
                        r.RequestTypes.Contains(term) ||
                        r.RequestedRole.Contains(term) ||
                        (r.DistrictCode != null && r.DistrictCode.Contains(term)) ||
                        (hasRequestStatus && r.Status == requestStatus) ||
                        (hasApprovalLevel && r.CurrentLevel == approvalLevel) ||
                        (hasSystemType && r.SystemType == systemType) ||
                        (hasAccessType && r.AccessType == accessType) ||
                        (r.Requester != null &&
                            (r.Requester.FirstName.Contains(term) ||
                             r.Requester.FathersName.Contains(term) ||
                             r.Requester.GFatherName.Contains(term) ||
                             r.Requester.EmployeeId.Contains(term) ||
                             r.Requester.PhoneNumber.Contains(term) ||
                             r.Requester.Email.Contains(term) ||
                             r.Requester.BranchCode.Contains(term) ||
                             r.Requester.BranchName.Contains(term) ||
                             (r.Requester.DistrictCode != null && r.Requester.DistrictCode.Contains(term)) ||
                             (r.Requester.DistrictName != null && r.Requester.DistrictName.Contains(term)))));
                }
            }

            var filteredRequests = await requestsQuery.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(filteredRequests / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            ViewBag.TotalRequests = totalRequests;
            ViewBag.FilteredRequestsCount = filteredRequests;
            ViewBag.PendingRequests = await reportRequestsQuery.CountAsync(r => r.Status == RequestStatus.Pending);
            ViewBag.ApprovedRequests = await reportRequestsQuery.CountAsync(r => r.Status == RequestStatus.Approved);
            ViewBag.RejectedRequests = await reportRequestsQuery.CountAsync(r => r.Status == RequestStatus.Rejected);
            ViewBag.CompletedRequests = await reportRequestsQuery.CountAsync(r => r.Status == RequestStatus.Completed);
            ViewBag.Requests = await requestsQuery
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();
            ViewBag.Page = page;
            ViewBag.PageSize = PageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.UserRole = userRole;
            ViewBag.UserName = $"{user.FirstName} {user.FathersName}";
            ViewBag.ShowReportSearch = true;
            ViewBag.SearchTerm = searchTerm;

            if (user.SystemRole == SystemRole.HOIT_MB || user.SystemRole == SystemRole.HOIT_CBS)
            {
                ViewBag.MobileBankingCount = await requestsQuery.CountAsync(r => r.SystemType == SystemType.MobileBanking);
                ViewBag.CBSCount = await requestsQuery.CountAsync(r => r.SystemType == SystemType.CBS);
                ViewBag.DistrictsCount = await requestsQuery.Select(r => r.DistrictCode).Distinct().CountAsync();
                ViewBag.BranchesCount = await requestsQuery.Select(r => r.BranchCode).Distinct().CountAsync();
                ViewBag.ShowExtraStats = true;
            }
            else if (user.SystemRole == SystemRole.District)
            {
                ViewBag.BranchesCount = await requestsQuery.Select(r => r.BranchCode).Distinct().CountAsync();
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
        // BRANCH-DISTRICT MAPPINGS - Admin only (HOIT bootstrap until first Admin)
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> BranchMappings(int page = 1, string? searchTerm = null)
        {
            if (!await CanManageAdminDataAsync())
            {
                TempData["Error"] = "Access denied. Admin role required.";
                return RedirectToAction("Index");
            }

            await LoadBranchMappingPageAsync(page, searchTerm);
            return View(new BranchMappingViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BranchMappings(
            BranchMappingViewModel model,
            int page = 1,
            string? searchTerm = null)
        {
            if (!await CanManageAdminDataAsync())
            {
                TempData["Error"] = "Access denied. Admin role required.";
                return RedirectToAction("Index");
            }

            model.BranchCode = model.BranchCode?.Trim() ?? string.Empty;
            model.BranchName = model.BranchName?.Trim() ?? string.Empty;
            model.DistrictCode = model.DistrictCode?.Trim() ?? string.Empty;
            model.DistrictName = model.DistrictName?.Trim() ?? string.Empty;

            if (ModelState.IsValid)
            {
                var districtNameConflict = await _context.Branches.AnyAsync(branch =>
                    branch.DistrictCode == model.DistrictCode &&
                    branch.BranchCode.Trim() != model.BranchCode &&
                    branch.DistrictName != model.DistrictName);

                if (districtNameConflict)
                {
                    ModelState.AddModelError(
                        nameof(model.DistrictName),
                        "This district code is already associated with a different district name.");
                }
            }

            if (ModelState.IsValid)
            {
                var branch = await _context.Branches
                    .FirstOrDefaultAsync(item => item.BranchCode.Trim() == model.BranchCode);

                var isNewBranch = branch == null;
                if (branch == null)
                {
                    branch = new Branch();
                    _context.Branches.Add(branch);
                }

                branch.BranchCode = model.BranchCode;
                branch.BranchName = model.BranchName;
                branch.DistrictCode = model.DistrictCode;
                branch.DistrictName = model.DistrictName;

                await _context.SaveChangesAsync();

                TempData["Success"] = isNewBranch
                    ? $"Branch {branch.BranchCode} was added to district {branch.DistrictName}."
                    : $"Branch {branch.BranchCode} mapping was updated.";
                return RedirectToAction(nameof(BranchMappings), new { page, searchTerm });
            }

            await LoadBranchMappingPageAsync(page, searchTerm);
            return View(model);
        }

        private async Task LoadBranchMappingPageAsync(int page, string? searchTerm = null)
        {
            searchTerm = searchTerm?.Trim();
            IQueryable<Branch> branchesQuery = _context.Branches;
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                foreach (var term in searchTerm.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    branchesQuery = branchesQuery.Where(branch =>
                        branch.BranchCode.Contains(term) ||
                        branch.BranchName.Contains(term) ||
                        (branch.DistrictCode != null && branch.DistrictCode.Contains(term)) ||
                        (branch.DistrictName != null && branch.DistrictName.Contains(term)));
                }
            }

            var totalCount = await branchesQuery.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            ViewBag.Branches = await branchesQuery
                .OrderBy(branch => branch.DistrictCode)
                .ThenBy(branch => branch.BranchCode)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();
            ViewBag.Page = page;
            ViewBag.PageSize = PageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;
            ViewBag.SearchTerm = searchTerm;
        }

        private async Task<bool> CanManageAdminDataAsync()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
            {
                return false;
            }

            var currentUser = await _context.Users.FindAsync(userId.Value);
            if (currentUser == null || !currentUser.IsActive)
            {
                return false;
            }

            if (currentUser.SystemRole == SystemRole.Admin)
            {
                return true;
            }

            if (currentUser.SystemRole != SystemRole.HOIT_MB &&
                currentUser.SystemRole != SystemRole.HOIT_CBS)
            {
                return false;
            }

            return !await _context.Users.AnyAsync(
                account => account.IsActive && account.SystemRole == SystemRole.Admin);
        }

        // =========================================================
        // USER MANAGEMENT - Admin only (HOIT bootstrap until first Admin)
        // =========================================================
public async Task<IActionResult> UserManagement(int page = 1, string? searchTerm = null)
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

    if (!currentUser.IsActive || !await CanManageAdminDataAsync())
    {
        TempData["Error"] = "Access denied. Admin role required.";
        return RedirectToAction("Index", "Dashboard");
    }

    ViewBag.IsBootstrapMode = currentUser.SystemRole != SystemRole.Admin;
    searchTerm = searchTerm?.Trim();
    IQueryable<User> usersQuery = _context.Users;
    if (!string.IsNullOrWhiteSpace(searchTerm))
    {
        foreach (var term in searchTerm.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var isRole = Enum.TryParse<SystemRole>(term, true, out var role) &&
                Enum.IsDefined(typeof(SystemRole), role);
            var isStatus = string.Equals(term, "active", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(term, "inactive", StringComparison.OrdinalIgnoreCase);
            var activeStatus = string.Equals(term, "active", StringComparison.OrdinalIgnoreCase);

            usersQuery = usersQuery.Where(user =>
                user.FirstName.Contains(term) ||
                user.FathersName.Contains(term) ||
                user.GFatherName.Contains(term) ||
                user.Email.Contains(term) ||
                user.EmployeeId.Contains(term) ||
                user.BranchCode.Contains(term) ||
                user.BranchName.Contains(term) ||
                (user.DistrictCode != null && user.DistrictCode.Contains(term)) ||
                (user.DistrictName != null && user.DistrictName.Contains(term)) ||
                (isRole && user.SystemRole == role) ||
                (isStatus && user.IsActive == activeStatus));
        }
    }

    var totalCount = await usersQuery.CountAsync();
    var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
    page = Math.Clamp(page, 1, totalPages);
    var users = await usersQuery
        .OrderByDescending(u => u.CreatedAt)
        .ThenByDescending(u => u.Id)
        .Skip((page - 1) * PageSize)
        .Take(PageSize)
        .ToListAsync();

    ViewBag.Page = page;
    ViewBag.PageSize = PageSize;
    ViewBag.TotalPages = totalPages;
    ViewBag.TotalCount = totalCount;
    ViewBag.SearchTerm = searchTerm;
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

    if (!currentUser.IsActive || !await CanManageAdminDataAsync())
    {
        TempData["Error"] = "Access denied. Admin role required.";
        return RedirectToAction("Index", "Dashboard");
    }

    var user = await _context.Users.FindAsync(id);
    if (user == null)
    {
        return NotFound();
    }

    ViewBag.CanEditLocation = currentUser.SystemRole == SystemRole.Admin;
    ViewBag.Branches = await _context.Branches
        .OrderBy(branch => branch.BranchCode)
        .ToListAsync();
    ViewBag.Districts = await _context.Branches
        .Where(branch => branch.DistrictCode != null && branch.DistrictCode != "")
        .Select(branch => new Branch
        {
            DistrictCode = branch.DistrictCode,
            DistrictName = branch.DistrictName
        })
        .Distinct()
        .OrderBy(district => district.DistrictCode)
        .ToListAsync();

    return View(user);
}

// =========================================================
// EDIT USER ROLES - POST
// =========================================================
[ValidateAntiForgeryToken]
[HttpPost]
public async Task<IActionResult> EditUserRoles(
    int id,
    SystemRole systemRole,
    bool isActive,
    string? branchCode,
    string? districtCode)
{
    var userId = HttpContext.Session.GetInt32("UserId");
    if (userId == null)
    {
        return RedirectToAction("Login", "Account");
    }

    var currentUser = await _context.Users.FindAsync(userId.Value);
    if (currentUser == null || !currentUser.IsActive ||
        !await CanManageAdminDataAsync())
    {
        TempData["Error"] = "Access denied.";
        return RedirectToAction("Index", "Dashboard");
    }

    var user = await _context.Users.FindAsync(id);
    if (user == null)
    {
        return NotFound();
    }

    if (currentUser.SystemRole == SystemRole.Admin)
    {
        var normalizedBranchCode = branchCode?.Trim();
        var normalizedDistrictCode = districtCode?.Trim();
        var branch = string.IsNullOrWhiteSpace(normalizedBranchCode)
            ? null
            : await _context.Branches
                .FirstOrDefaultAsync(item => item.BranchCode == normalizedBranchCode);
        var district = string.IsNullOrWhiteSpace(normalizedDistrictCode)
            ? null
            : await _context.Branches
                .Where(item => item.DistrictCode == normalizedDistrictCode)
                .Select(item => new { item.DistrictCode, item.DistrictName })
                .FirstOrDefaultAsync();

        if (!string.IsNullOrWhiteSpace(normalizedBranchCode) && branch == null)
        {
            TempData["Error"] = "Select a branch code that exists in the Branches table.";
            return RedirectToAction("EditUserRoles", new { id });
        }

        if (!string.IsNullOrWhiteSpace(normalizedDistrictCode) && district == null)
        {
            TempData["Error"] = "Select a district code that exists in the Branches table.";
            return RedirectToAction("EditUserRoles", new { id });
        }

        if (branch != null && district != null && branch.DistrictCode != district.DistrictCode)
        {
            TempData["Error"] = "The selected branch does not belong to the selected district.";
            return RedirectToAction("EditUserRoles", new { id });
        }

        user.BranchCode = branch?.BranchCode ?? string.Empty;
        user.BranchName = branch?.BranchName ?? string.Empty;
        user.DistrictCode = branch?.DistrictCode ?? district?.DistrictCode;
        user.DistrictName = branch?.DistrictName ?? district?.DistrictName;
    }

    if (!Enum.IsDefined(typeof(SystemRole), systemRole))
    {
        TempData["Error"] = "Select a valid system role.";
        return RedirectToAction("EditUserRoles", new { id });
    }

    var activeAdminExists = await _context.Users.AnyAsync(
        account => account.IsActive && account.SystemRole == SystemRole.Admin);
    var bootstrapSelfPromotion = !activeAdminExists &&
        id == currentUser.Id &&
        (currentUser.SystemRole == SystemRole.HOIT_MB ||
         currentUser.SystemRole == SystemRole.HOIT_CBS) &&
        systemRole == SystemRole.Admin &&
        isActive;

    if (id == currentUser.Id &&
        (systemRole != user.SystemRole || isActive != user.IsActive) &&
        !bootstrapSelfPromotion)
    {
        TempData["Error"] = "You cannot change your own role or active status.";
        return RedirectToAction("EditUserRoles", new { id });
    }

    if (user.SystemRole == SystemRole.Admin &&
        (systemRole != SystemRole.Admin || !isActive))
    {
        var anotherActiveAdminExists = await _context.Users.AnyAsync(account =>
            account.Id != user.Id &&
            account.IsActive &&
            account.SystemRole == SystemRole.Admin);

        if (!anotherActiveAdminExists)
        {
            TempData["Error"] = "At least one active Admin account must remain.";
            return RedirectToAction("EditUserRoles", new { id });
        }
    }

    var firstActiveAdminAssignment = !activeAdminExists &&
        systemRole == SystemRole.Admin &&
        isActive &&
        (user.SystemRole != SystemRole.Admin || !user.IsActive);

    if (systemRole == SystemRole.BranchManager)
    {
        var assignedBranchCode = user.BranchCode?.Trim();
        var branch = string.IsNullOrWhiteSpace(assignedBranchCode)
            ? null
            : await _context.Branches
                .FirstOrDefaultAsync(item => item.BranchCode == assignedBranchCode);

        if (branch == null)
        {
            TempData["Error"] = "Assign a branch code that exists in the Branches table before making this user a Branch Manager.";
            return RedirectToAction("EditUserRoles", new { id });
        }

        user.BranchCode = branch.BranchCode;
        user.BranchName = branch.BranchName;
        user.DistrictCode = branch.DistrictCode;
        user.DistrictName = branch.DistrictName;
    }
    else if (systemRole == SystemRole.District)
    {
        var normalizedDistrictCode = user.DistrictCode?.Trim();
        var district = string.IsNullOrWhiteSpace(normalizedDistrictCode)
            ? null
            : await _context.Branches
                .Where(branch => branch.DistrictCode == normalizedDistrictCode)
                .Select(branch => new { branch.DistrictCode, branch.DistrictName })
                .FirstOrDefaultAsync();

        if (district == null)
        {
            TempData["Error"] = "Enter a district code that exists in the Branches table.";
            return RedirectToAction("EditUserRoles", new { id });
        }

        user.DistrictCode = district.DistrictCode;
        user.DistrictName = district.DistrictName;
    }

    user.SystemRole = systemRole;
    user.IsActive = isActive;
    user.UpdatedAt = DateTime.Now;

    await _context.SaveChangesAsync();

    TempData["Success"] = "User role updated successfully!";
    if (firstActiveAdminAssignment)
    {
        if (id == currentUser.Id)
        {
            HttpContext.Session.SetString("AdminBootstrapAvailable", "False");
            HttpContext.Session.SetString("SystemRole", SystemRole.Admin.ToString());
            return RedirectToAction(nameof(AdminDashboard));
        }

        if (currentUser.SystemRole != SystemRole.Admin)
        {
            HttpContext.Session.SetString("AdminBootstrapAvailable", "False");
            return RedirectToAction("Index", "Dashboard");
        }
    }

    return RedirectToAction("UserManagement");
}

private IQueryable<Request> GetRequestsForDistrict(string? districtCode)
{
    if (string.IsNullOrWhiteSpace(districtCode))
    {
        return _context.Requests.Where(_ => false);
    }

    return _context.Requests.Where(request =>
        _context.Branches.Any(branch =>
            branch.BranchCode == request.BranchCode &&
            branch.DistrictCode == districtCode));
}
    }
    
}