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

                var requestNumber = GenerateRequestNumber();
                var requestTypesString = string.Join(",", model.SelectedRequestTypes);

                var request = new Request
                {
                    RequestNumber = requestNumber,
                    RequesterId = userId.Value,
                    FirstName = model.FirstName,
                    FathersName = model.FathersName,
                    GFatherName = model.GFatherName,
                    BranchCode = model.BranchCode,
                    BranchName = model.BranchName,
                    DistrictCode = user.DistrictCode,
                    EmployeeId = model.EmployeeId,
                    PhoneNumber = model.PhoneNumber,
                    RequestTypes = requestTypesString,
                    AccessType = model.AccessType,
                    StartDate = model.StartDate,
                    EndDate = model.EndDate,
                    SystemType = model.SystemType,
                    RequestedRole = model.RequestedRole,
                    CurrentLevel = GetNextApprovalLevel(user.SystemRole, model.SystemType),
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

            model.RequestTypes = Enum.GetValues(typeof(RequestType)).Cast<RequestType>().ToList();
            model.AccessTypes = Enum.GetValues(typeof(AccessType)).Cast<AccessType>().ToList();
            model.SystemTypes = Enum.GetValues(typeof(SystemType)).Cast<SystemType>().ToList();

            return View(model);
        }

        // =========================================================
        // HELPER: Get Next Approval Level
        // =========================================================
        private SystemRole GetNextApprovalLevel(SystemRole requesterRole, SystemType? systemType = null)
        {
            switch (requesterRole)
            {
                case SystemRole.BranchUser:
                    return SystemRole.BranchManager;      // Branch User → Branch Manager

                case SystemRole.BranchManager:
                    return SystemRole.District;            // Branch Manager → District

                case SystemRole.District:
                    if (systemType == SystemType.CBS)
                        return SystemRole.HOIT_CBS;        // District → HOIT_CBS
                    else
                        return SystemRole.HOIT_MB;         // District → HOIT_MB

                default:
                    return SystemRole.BranchManager;
            }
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
            else
            {
                return Enum.GetValues(typeof(InternalRole))
                    .Cast<InternalRole>()
                    .Select(r => r.ToString())
                    .ToList();
            }
        }

        // =========================================================
        // PENDING REQUESTS
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> PendingRequests(string? systemTypeFilter = null)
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

            var userRole = HttpContext.Session.GetString("SystemRole");

            SystemRole role;
            if (!string.IsNullOrEmpty(userRole) &&
                Enum.TryParse<SystemRole>(userRole, out var parsedRole))
            {
                role = parsedRole;
            }
            else
            {
                role = currentUser.SystemRole;
            }

            List<Request> pendingRequests = new List<Request>();

            switch (role)
            {
                case SystemRole.BranchManager:
                    pendingRequests = await _context.Requests
                        .Include(r => r.Requester)
                        .Where(r =>
                            r.CurrentLevel == SystemRole.BranchManager &&
                            r.Status == RequestStatus.Pending &&
                            r.BranchCode == currentUser.BranchCode)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    break;

                case SystemRole.District:
                    pendingRequests = await _context.Requests
                        .Include(r => r.Requester)
                        .Where(r =>
                            r.CurrentLevel == SystemRole.District &&
                            r.Status == RequestStatus.Pending &&
                            r.DistrictCode == currentUser.DistrictCode)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    break;

                case SystemRole.HOIT_MB:
                    pendingRequests = await _context.Requests
                        .Include(r => r.Requester)
                        .Where(r =>
                            r.CurrentLevel == SystemRole.HOIT_MB &&
                            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                            r.SystemType == SystemType.MobileBanking)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    break;

                case SystemRole.HOIT_CBS:
                    pendingRequests = await _context.Requests
                        .Include(r => r.Requester)
                        .Where(r =>
                            r.CurrentLevel == SystemRole.HOIT_CBS &&
                            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                            r.SystemType == SystemType.CBS)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                    break;

                default:
                    pendingRequests = new List<Request>();
                    break;
            }

            ViewBag.PendingCount = pendingRequests.Count;
            ViewBag.UserBranch = currentUser.BranchCode;
            ViewBag.CurrentRole = role;
            ViewBag.SystemTypeFilter = systemTypeFilter;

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

            // Prevent self-approval
            if (request.RequesterId == userId)
            {
                TempData["Error"] = "You cannot approve your own request!";
                return RedirectToAction("Details", new { id = id });
            }

            // Check permission
            var userRole = HttpContext.Session.GetString("SystemRole");
            var currentUserRole = Enum.Parse<SystemRole>(userRole ?? "BranchUser");

            if (request.CurrentLevel != currentUserRole)
            {
                TempData["Error"] = $"You are not authorized to approve this request. Current level: {request.CurrentLevel}";
                return RedirectToAction("Details", new { id = id });
            }
            if (currentUserRole == SystemRole.District)
            {
                var currentUser = await _context.Users.FindAsync(userId.Value);
                if (currentUser == null || request.DistrictCode != currentUser.DistrictCode)
                {
                    TempData["Error"] = "You are not authorized to approve requests outside your district.";
                    return RedirectToAction("Details", new { id = id });
                }
            }

            SystemRole nextLevel = SystemRole.BranchManager;

            switch (request.CurrentLevel)
            {
                case SystemRole.BranchManager:
                    // Branch Manager approves → Forward to HOIT_MB or HOIT_CBS
                    if (request.SystemType == SystemType.CBS)
                        nextLevel = SystemRole.HOIT_CBS;
                    else
                        nextLevel = SystemRole.HOIT_MB;
                    break;

                case SystemRole.District:
                    // District approves → Forward to HOIT_MB or HOIT_CBS
                    if (request.SystemType == SystemType.CBS)
                        nextLevel = SystemRole.HOIT_CBS;
                    else
                        nextLevel = SystemRole.HOIT_MB;
                    break;

                case SystemRole.HOIT_MB:
                case SystemRole.HOIT_CBS:
                    // HOIT approves → Complete
                    request.Status = RequestStatus.Completed;
                    request.CurrentLevel = request.SystemType == SystemType.CBS
                        ? SystemRole.HOIT_CBS
                        : SystemRole.HOIT_MB;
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

            // PREVENT SELF-REJECTION
            if (request.RequesterId == userId)
            {
                TempData["Error"] = "You cannot reject your own request!";
                return RedirectToAction("Details", new { id = id });
            }

            // CHECK IF USER HAS PERMISSION AT THIS LEVEL
            var userRole = HttpContext.Session.GetString("SystemRole");
            var currentUserRole = Enum.Parse<SystemRole>(userRole ?? "BranchUser");

            if (request.CurrentLevel != currentUserRole)
            {
                TempData["Error"] = $"You are not authorized to reject this request. Current level: {request.CurrentLevel}";
                return RedirectToAction("Details", new { id = id });
            }

            if (currentUserRole == SystemRole.District)
            {
                var currentUser = await _context.Users.FindAsync(userId.Value);
                if (currentUser == null || request.DistrictCode != currentUser.DistrictCode)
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
                request.DistrictCode != currentUser.DistrictCode)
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

                request.FirstName = model.FirstName;
                request.FathersName = model.FathersName;
                request.GFatherName = model.GFatherName;
                request.BranchCode = model.BranchCode;
                request.BranchName = model.BranchName;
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