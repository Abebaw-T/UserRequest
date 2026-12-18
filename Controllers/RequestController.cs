using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserRequest.Models;
using UserRequest.Models.ViewModels;
using UserRequest.Data;

namespace UserRequest.Controllers
{
    public class RequestController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const int PageSize = 10;

        public RequestController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // CREATE REQUEST - GET
        // =========================================================
        [HttpGet]
        public IActionResult Create()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var model = new RequestViewModel
            {
                RequestDate = DateTime.Now,
                RequestTypes = Enum.GetValues(typeof(RequestType)).Cast<RequestType>().ToList(),
                AccessTypes = Enum.GetValues(typeof(AccessType)).Cast<AccessType>().ToList(),
                SystemTypes = Enum.GetValues(typeof(SystemType)).Cast<SystemType>().ToList(),
                SystemType = SystemType.MobileBanking
            };

            var user = _context.Users.Find(userId.Value);
            if (user != null)
            {
                model.FirstName = user.FirstName;
                model.FathersName = user.FathersName;
                model.GFatherName = user.GFatherName;
                model.EmployeeId = user.EmployeeId;
                model.BranchCode = user.BranchCode;
                model.BranchName = user.BranchName;
                model.PhoneNumber = user.PhoneNumber;
            }

            return View(model);
        }

        // =========================================================
        // CREATE REQUEST - POST
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> Create(RequestViewModel model)
        {
            if (!IsValidRequestedRole(model.SystemType, model.RequestedRole))
            {
                ModelState.AddModelError(nameof(model.RequestedRole), "Select a valid role for the selected system.");
            }

            if (ModelState.IsValid)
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

                var branch = await FindMappedBranchAsync(model.BranchCode);
                if (branch == null)
                {
                    ModelState.AddModelError(
                        nameof(model.BranchCode),
                        $"Branch code '{model.BranchCode?.Trim()}' is not configured. An HOIT_MB or HOIT_CBS administrator must add it under Dashboard > Branch-District Mapping.");
                }
                else if (string.IsNullOrWhiteSpace(branch.DistrictCode))
                {
                    ModelState.AddModelError(
                        nameof(model.BranchCode),
                        $"Branch '{branch.BranchCode}' has no district mapping. An HOIT_MB or HOIT_CBS administrator must update it under Dashboard > Branch-District Mapping.");
                }
                else
                {
                    var requestNumber = GenerateRequestNumber();
                    var requestTypesString = string.Join(",", model.SelectedRequestTypes);

                    var request = new Request
                    {
                        RequestNumber = requestNumber,
                        RequesterId = userId.Value,
                        FirstName = model.FirstName,
                        FathersName = model.FathersName,
                        GFatherName = model.GFatherName,
                        BranchCode = branch.BranchCode,
                        BranchName = branch.BranchName,
                        DistrictCode = branch.DistrictCode,
                        EmployeeId = model.EmployeeId,
                        PhoneNumber = model.PhoneNumber,
                        RequestTypes = requestTypesString,
                        AccessType = model.AccessType,
                        StartDate = model.StartDate,
                        EndDate = model.EndDate,
                        SystemType = model.SystemType,
                        RequestedRole = model.RequestedRole,
                        CurrentLevel = GetNextApprovalLevel(user.SystemRole, model.SystemType, model.RequestedRole),
                        Status = RequestStatus.Pending
                    };

                    _context.Requests.Add(request);
                    await _context.SaveChangesAsync();

                    var history = new RequestHistory
                    {
                        RequestId = request.Id,
                        ActionBy = userId.Value,
                        Action = ActionType.Submitted,
                        Remarks = $"System: {model.SystemType}, Role: {model.RequestedRole}",
                        ActionLevel = user.SystemRole
                    };

                    _context.RequestHistories.Add(history);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Request submitted successfully! Request Number: " + requestNumber;
                    return RedirectToAction("History");
                }
            }

            model.RequestTypes = Enum.GetValues(typeof(RequestType)).Cast<RequestType>().ToList();
            model.AccessTypes = Enum.GetValues(typeof(AccessType)).Cast<AccessType>().ToList();
            model.SystemTypes = Enum.GetValues(typeof(SystemType)).Cast<SystemType>().ToList();

            return View(model);
        }

        // =========================================================
        // HELPER: Get Next Approval Level
        // =========================================================
        private static SystemRole GetNextApprovalLevel(
            SystemRole requesterRole,
            SystemType systemType,
            string requestedRole)
        {
            switch (requesterRole)
            {
                case SystemRole.BranchUser:
                    return SystemRole.BranchManager;

                case SystemRole.BranchManager:
                    return SystemRole.District;

                default:
                    return GetFinalApprovalRole(systemType, requestedRole);
            }
        }

        private static SystemRole GetFinalApprovalRole(SystemType systemType, string requestedRole)
        {
            return systemType switch
            {
                SystemType.CBS => SystemRole.HOIT_CBS,
                SystemType.MobileBanking => SystemRole.HOIT_MB,
                SystemType.PrivilegedAccess => SystemRole.HOIT_SYS,
                _ => throw new ArgumentOutOfRangeException(nameof(systemType), systemType, "Unsupported request system type.")
            };
        }

        private static bool IsValidRequestedRole(SystemType systemType, string? requestedRole)
        {
            if (string.IsNullOrWhiteSpace(requestedRole))
            {
                return false;
            }

            return systemType switch
            {
                SystemType.MobileBanking =>
                    Enum.TryParse<InternalRole>(requestedRole, out var mobileRole) &&
                    Enum.IsDefined(typeof(InternalRole), mobileRole),
                SystemType.CBS =>
                    Enum.TryParse<CBSRole>(requestedRole, out var cbsRole) &&
                    Enum.IsDefined(typeof(CBSRole), cbsRole),
                SystemType.PrivilegedAccess =>
                    Enum.TryParse<PrivilegedRole>(requestedRole, out var privilegedRole) &&
                    Enum.IsDefined(typeof(PrivilegedRole), privilegedRole),
                _ => false
            };
        }

        private Task<Branch?> FindMappedBranchAsync(string? branchCode)
        {
            if (string.IsNullOrWhiteSpace(branchCode))
            {
                return Task.FromResult<Branch?>(null);
            }

            var normalizedBranchCode = branchCode.Trim();
            return _context.Branches.FirstOrDefaultAsync(branch =>
                branch.BranchCode.Trim() == normalizedBranchCode);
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

        private Task<bool> IsBranchInDistrictAsync(string? branchCode, string? districtCode)
        {
            if (string.IsNullOrWhiteSpace(branchCode) || string.IsNullOrWhiteSpace(districtCode))
            {
                return Task.FromResult(false);
            }

            return _context.Branches.AnyAsync(branch =>
                branch.BranchCode == branchCode &&
                branch.DistrictCode == districtCode);
        }

        // =========================================================
        // HELPER: Get Roles for System Type
        // =========================================================
        private List<string> GetRolesForSystem(SystemType systemType)
        {
            if (systemType == SystemType.CBS)
            {
                return Enum.GetValues(typeof(CBSRole))
                    .Cast<CBSRole>()
                    .Select(r => r.ToString())
                    .ToList();
            }

            if (systemType == SystemType.PrivilegedAccess)
            {
                return Enum.GetValues(typeof(PrivilegedRole))
                    .Cast<PrivilegedRole>()
                    .Select(r => r.ToString())
                    .ToList();
            }

            return Enum.GetValues(typeof(InternalRole))
                .Cast<InternalRole>()
                .Select(r => r.ToString())
                .ToList();
        }

        // =========================================================
        // PENDING REQUESTS
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> PendingRequests(
            string? systemTypeFilter = null,
            string? searchTerm = null,
            int page = 1)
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

            var role = currentUser.SystemRole;

            IQueryable<Request> pendingQuery = _context.Requests;

            switch (role)
            {
                case SystemRole.BranchManager:
                    pendingQuery = pendingQuery.Where(r =>
                            r.CurrentLevel == SystemRole.BranchManager &&
                            r.Status == RequestStatus.Pending &&
                            r.BranchCode == currentUser.BranchCode);
                    break;

                case SystemRole.District:
                    pendingQuery = GetRequestsForDistrict(currentUser.DistrictCode)
                        .Where(r =>
                            r.CurrentLevel == SystemRole.District &&
                            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved));
                    break;

                case SystemRole.HOIT_MB:
                    pendingQuery = pendingQuery.Where(r =>
                            r.CurrentLevel == SystemRole.HOIT_MB &&
                            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                            r.SystemType == SystemType.MobileBanking);
                    break;

                case SystemRole.HOIT_CBS:
                    pendingQuery = pendingQuery.Where(r =>
                            r.CurrentLevel == SystemRole.HOIT_CBS &&
                            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                            r.SystemType == SystemType.CBS);
                    break;

                case SystemRole.HOIT_SYS:
                    pendingQuery = pendingQuery.Where(r =>
                            r.CurrentLevel == SystemRole.HOIT_SYS &&
                            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                            r.SystemType == SystemType.PrivilegedAccess);
                    break;

                default:
                    pendingQuery = pendingQuery.Where(_ => false);
                    break;
            }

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
                    if (!hasSystemType && string.Equals(term, "mobile", StringComparison.OrdinalIgnoreCase))
                    {
                        hasSystemType = true;
                        systemType = SystemType.MobileBanking;
                    }

                    pendingQuery = pendingQuery.Where(r =>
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

            var totalCount = await pendingQuery.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var pendingRequests = await pendingQuery
                .Include(r => r.Requester)
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            ViewBag.PendingCount = totalCount;
            ViewBag.UserBranch = currentUser.BranchCode;
            ViewBag.CurrentRole = role;
            ViewBag.SystemTypeFilter = systemTypeFilter;
            ViewBag.SearchTerm = searchTerm;
            ViewBag.Page = page;
            ViewBag.PageSize = PageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;

            return View(pendingRequests);
        }

        // =========================================================
        // APPROVE REQUEST - FIXED FOR HOIT_MB and HOIT_CBS
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> Approve(int id, string remarks)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var request = await _context.Requests.FindAsync(id);
            if (request == null)
            {
                return NotFound();
            }

            if (request.Status != RequestStatus.Pending && request.Status != RequestStatus.Approved)
            {
                TempData["Error"] = "Only requests awaiting an approval can be approved.";
                return RedirectToAction("Details", new { id });
            }

            var currentUser = await _context.Users.FindAsync(userId.Value);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Prevent self-approval
            if (request.RequesterId == userId)
            {
                TempData["Error"] = "You cannot approve your own request!";
                return RedirectToAction("Details", new { id = id });
            }

            // Check permission
            var currentUserRole = currentUser.SystemRole;

            if (request.CurrentLevel != currentUserRole)
            {
                TempData["Error"] = $"You are not authorized to approve this request. Current level: {request.CurrentLevel}";
                return RedirectToAction("Details", new { id = id });
            }
            if (currentUserRole == SystemRole.District)
            {
                if (!await IsBranchInDistrictAsync(request.BranchCode, currentUser.DistrictCode))
                {
                    TempData["Error"] = "You are not authorized to approve requests outside your district.";
                    return RedirectToAction("Details", new { id = id });
                }
            }

            SystemRole nextLevel = SystemRole.BranchManager;

            switch (request.CurrentLevel)
            {
                case SystemRole.BranchManager:
                    nextLevel = SystemRole.District;
                    break;

                case SystemRole.District:
                    nextLevel = GetFinalApprovalRole(request.SystemType, request.RequestedRole);
                    break;

                case SystemRole.HOIT_MB:
                case SystemRole.HOIT_CBS:
                case SystemRole.HOIT_SYS:
                    request.Status = RequestStatus.Completed;
                    request.CurrentLevel = currentUserRole;
                    break;

                default:
                    return BadRequest();
            }

            if (request.Status != RequestStatus.Completed)
            {
                request.CurrentLevel = nextLevel;
                request.Status = RequestStatus.Approved;
            }

            request.UpdatedAt = DateTime.Now;
            _context.Entry(request).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            var history = new RequestHistory
            {
                RequestId = request.Id,
                ActionBy = userId.Value,
                Action = request.Status == RequestStatus.Completed ? ActionType.Completed : ActionType.Approved,
                Remarks = string.IsNullOrEmpty(remarks) ? "Request approved" : remarks,
                ActionLevel = currentUserRole
            };

            _context.RequestHistories.Add(history);
            await _context.SaveChangesAsync();

            TempData["Success"] = request.Status == RequestStatus.Completed
                ? "Request completed successfully!"
                : $"Request forwarded to {nextLevel}";

            return RedirectToAction("Index", "Dashboard");
        }
        // =========================================================
        // REJECT REQUEST - FIXED FOR HOIT_MB and HOIT_CBS
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> Reject(int id, string remarks)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var request = await _context.Requests.FindAsync(id);
            if (request == null)
            {
                return NotFound();
            }

            if (request.Status != RequestStatus.Pending && request.Status != RequestStatus.Approved)
            {
                TempData["Error"] = "Only requests awaiting an approval can be rejected.";
                return RedirectToAction("Details", new { id });
            }

            var currentUser = await _context.Users.FindAsync(userId.Value);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // PREVENT SELF-REJECTION
            if (request.RequesterId == userId)
            {
                TempData["Error"] = "You cannot reject your own request!";
                return RedirectToAction("Details", new { id = id });
            }

            // CHECK IF USER HAS PERMISSION AT THIS LEVEL
            var currentUserRole = currentUser.SystemRole;

            if (request.CurrentLevel != currentUserRole)
            {
                TempData["Error"] = $"You are not authorized to reject this request. Current level: {request.CurrentLevel}";
                return RedirectToAction("Details", new { id = id });
            }

            if (currentUserRole == SystemRole.District)
            {
                if (!await IsBranchInDistrictAsync(request.BranchCode, currentUser.DistrictCode))
                {
                    TempData["Error"] = "You are not authorized to reject requests outside your district.";
                    return RedirectToAction("Details", new { id = id });
                }
            }
            var requester = await _context.Users.FindAsync(request.RequesterId);
            SystemRole rejectLevel = SystemRole.BranchUser;

            if (requester != null)
            {
                rejectLevel = requester.SystemRole;
            }

            request.Status = RequestStatus.Rejected;
            request.CurrentLevel = rejectLevel;
            request.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            var history = new RequestHistory
            {
                RequestId = request.Id,
                ActionBy = userId.Value,
                Action = ActionType.Rejected,
                Remarks = string.IsNullOrEmpty(remarks) ? "Request rejected" : remarks,
                ActionLevel = currentUserRole
            };

            _context.RequestHistories.Add(history);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Request rejected and sent back to {rejectLevel}";
            return RedirectToAction("Index", "Dashboard");
        }

        // =========================================================
        // HISTORY
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> History()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var requests = await _context.Requests
                .Include(r => r.Requester)
                .Where(r => r.RequesterId == userId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return View(requests);
        }

        // =========================================================
        // DETAILS
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> Details(int id)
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

            var request = await _context.Requests
                .Include(r => r.Requester)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (request == null)
            {
                return NotFound();
            }

 
            if (currentUser.SystemRole == SystemRole.District &&
                !await IsBranchInDistrictAsync(request.BranchCode, currentUser.DistrictCode))
            {
                TempData["Error"] = "You are not authorized to view this request.";
                return RedirectToAction("Index", "Dashboard");
            }
            var history = await _context.RequestHistories
                .Include(h => h.User)
                .Where(h => h.RequestId == id)
                .OrderByDescending(h => h.CreatedAt)
                .ToListAsync();

            ViewBag.History = history;
            ViewBag.CurrentUserRole = currentUser.SystemRole;
            return View(request);
        }

        // =========================================================
        // EDIT REQUEST - GET
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var request = await _context.Requests
                .FirstOrDefaultAsync(r => r.Id == id && r.RequesterId == userId);

            if (request == null)
            {
                return NotFound();
            }

            if (request.Status != RequestStatus.Pending)
            {
                TempData["Error"] = "Only pending requests can be edited.";
                return RedirectToAction("Details", new { id = id });
            }

            var model = new RequestEditViewModel
            {
                Id = request.Id,
                RequestNumber = request.RequestNumber,
                FirstName = request.FirstName,
                FathersName = request.FathersName,
                GFatherName = request.GFatherName,
                BranchCode = request.BranchCode,
                BranchName = request.BranchName,
                EmployeeId = request.EmployeeId,
                PhoneNumber = request.PhoneNumber,
                AccessType = request.AccessType,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                SystemType = request.SystemType,
                RequestedRole = request.RequestedRole,
                SelectedRequestTypes = string.IsNullOrEmpty(request.RequestTypes)
                    ? new List<RequestType>()
                    : request.RequestTypes.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(t => Enum.Parse<RequestType>(t.Trim()))
                        .ToList(),
                RequestTypes = Enum.GetValues(typeof(RequestType)).Cast<RequestType>().ToList(),
                AccessTypes = Enum.GetValues(typeof(AccessType)).Cast<AccessType>().ToList(),
                SystemTypes = Enum.GetValues(typeof(SystemType)).Cast<SystemType>().ToList()
            };

            return View(model);
        }

        // =========================================================
        // EDIT REQUEST - POST
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> Edit(RequestEditViewModel model)
        {
            if (!IsValidRequestedRole(model.SystemType, model.RequestedRole))
            {
                ModelState.AddModelError(nameof(model.RequestedRole), "Select a valid role for the selected system.");
            }

            if (ModelState.IsValid)
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return RedirectToAction("Login", "Account");
                }

                var request = await _context.Requests
                    .FirstOrDefaultAsync(r => r.Id == model.Id && r.RequesterId == userId);

                if (request == null)
                {
                    return NotFound();
                }

                if (request.Status != RequestStatus.Pending)
                {
                    TempData["Error"] = "Only pending requests can be edited.";
                    return RedirectToAction("Details", new { id = model.Id });
                }

                var branch = await FindMappedBranchAsync(model.BranchCode);
                if (branch == null || string.IsNullOrWhiteSpace(branch.DistrictCode))
                {
                    ModelState.AddModelError(nameof(model.BranchCode), "Select a valid branch assigned to a district.");
                }
                else
                {
                    request.FirstName = model.FirstName;
                    request.FathersName = model.FathersName;
                    request.GFatherName = model.GFatherName;
                    request.BranchCode = branch.BranchCode;
                    request.BranchName = branch.BranchName;
                    request.DistrictCode = branch.DistrictCode;
                    request.EmployeeId = model.EmployeeId;
                    request.PhoneNumber = model.PhoneNumber;
                    request.AccessType = model.AccessType;
                    request.StartDate = model.StartDate;
                    request.EndDate = model.EndDate;
                    request.SystemType = model.SystemType;
                    request.RequestedRole = model.RequestedRole;
                    request.RequestTypes = string.Join(",", model.SelectedRequestTypes);
                    request.UpdatedAt = DateTime.Now;

                    await _context.SaveChangesAsync();

                    var history = new RequestHistory
                    {
                        RequestId = request.Id,
                        ActionBy = userId.Value,
                        Action = ActionType.Edited,
                        Remarks = "Request updated",
                        ActionLevel = SystemRole.BranchUser
                    };

                    _context.RequestHistories.Add(history);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Request updated successfully!";
                    return RedirectToAction("Details", new { id = request.Id });
                }
            }

            model.RequestTypes = Enum.GetValues(typeof(RequestType)).Cast<RequestType>().ToList();
            model.AccessTypes = Enum.GetValues(typeof(AccessType)).Cast<AccessType>().ToList();
            model.SystemTypes = Enum.GetValues(typeof(SystemType)).Cast<SystemType>().ToList();

            return View(model);
        }

        // =========================================================
        // GENERATE REQUEST NUMBER
        // =========================================================
        private string GenerateRequestNumber()
        {
            var prefix = "REQ";
            var date = DateTime.Now.ToString("yyyyMMdd");
            var random = new Random().Next(1000, 9999).ToString();
            return $"{prefix}-{date}-{random}";
        }
    }
}