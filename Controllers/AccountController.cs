using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserRequest.Models;
using UserRequest.Models.ViewModels;
using UserRequest.Data;
using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Net.Mail;

namespace UserRequest.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AccountController> _logger;
        private readonly IWebHostEnvironment _environment;

        public AccountController(
            ApplicationDbContext context,
            IConfiguration configuration,
            ILogger<AccountController> logger,
            IWebHostEnvironment environment)
        {
            _context = context;
            _configuration = configuration;
            _logger = logger;
            _environment = environment;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == model.Email);

                if (user != null && user.IsActive && VerifyPassword(model.Password, user.PasswordHash))
                {
                    if (!IsBCryptHash(user.PasswordHash))
                    {
                        user.PasswordHash = HashPassword(model.Password);
                        await _context.SaveChangesAsync();
                    }

                    HttpContext.Session.SetInt32("UserId", user.Id);
                    HttpContext.Session.SetString("UserEmail", user.Email);

                    HttpContext.Session.SetString("SystemRole", user.SystemRole.ToString());
                    var activeAdminExists = await _context.Users.AnyAsync(
                        account => account.IsActive && account.SystemRole == SystemRole.Admin);
                    HttpContext.Session.SetString(
                        "AdminBootstrapAvailable",
                        (!activeAdminExists).ToString());

                    return RedirectToAction("Index", "Dashboard");
                }

                ModelState.AddModelError("", "Invalid email or password.");
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            await PopulateRegistrationBranchesAsync();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (await _context.Users.AnyAsync(u => u.Email == model.Email))
                {
                    ModelState.AddModelError("Email", "Email already exists.");
                    await PopulateRegistrationBranchesAsync();
                    return View(model);
                }

                var branchCode = model.BranchCode.Trim();
                var branch = await _context.Branches
                    .FirstOrDefaultAsync(item => item.BranchCode == branchCode);

                if (branch == null)
                {
                    ModelState.AddModelError(
                        nameof(model.BranchCode),
                        "Select a branch from the configured branch list.");
                    await PopulateRegistrationBranchesAsync();
                    return View(model);
                }

                var user = new User
                {
                    FirstName = model.FirstName,
                    FathersName = model.FathersName,
                    GFatherName = model.GFatherName,
                    Email = model.Email,
                    PasswordHash = HashPassword(model.Password),
                    EmployeeId = model.EmployeeId,
                    BranchCode = branch.BranchCode,
                    BranchName = branch.BranchName,
                    DistrictCode = branch.DistrictCode,
                    DistrictName = branch.DistrictName,
                    PhoneNumber = model.PhoneNumber,

                    SystemRole = SystemRole.BranchUser
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Registration complete. Sign in with your email and password to continue.";
                return RedirectToAction("Login");
            }

            await PopulateRegistrationBranchesAsync();
            return View(model);
        }

        public async Task<IActionResult> Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [ValidateAntiForgeryToken]
        [HttpPost]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(account =>
                    account.Email == model.Email.Trim() &&
                    account.IsActive);

            if (user == null)
            {
                _logger.LogInformation("Password reset requested for an address without an active account.");
            }
            else
            {
                var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                    .Replace("+", "-", StringComparison.Ordinal)
                    .Replace("/", "_", StringComparison.Ordinal)
                    .TrimEnd('=');
                user.PasswordResetTokenHash = HashResetToken(token);
                user.PasswordResetTokenExpiresAt = DateTime.UtcNow.AddMinutes(30);
                await _context.SaveChangesAsync();

                var resetPath = Url.Action(
                    nameof(ResetPassword),
                    "Account",
                    new { email = user.Email, token });

                try
                {
                    if (string.IsNullOrWhiteSpace(resetPath))
                    {
                        throw new InvalidOperationException("The password reset URL could not be generated.");
                    }

                    await SendPasswordResetEmailAsync(user.Email, resetPath);
                    _logger.LogInformation("Password reset email submitted to the SMTP server.");
                }
                catch (SmtpException exception)
                {
                    await ClearPasswordResetTokenAsync(user);
                    _logger.LogError(exception, "Password reset email delivery failed.");
                }
                catch (InvalidOperationException exception)
                {
                    await ClearPasswordResetTokenAsync(user);
                    _logger.LogError(exception, "Password reset email delivery is not configured.");
                }
                catch (FormatException exception)
                {
                    await ClearPasswordResetTokenAsync(user);
                    _logger.LogError(exception, "Password reset email settings contain an invalid address or URL.");
                }
            }

            TempData["Success"] =
                "If an active account matches that email, reset instructions will be sent. Check your inbox and spam folder.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        [HttpGet]
        public async Task<IActionResult> ResetPassword(string email, string token)
        {
            var model = new ResetPasswordViewModel { Email = email, Token = token };
            ViewBag.ResetTokenValid = await FindUserWithValidResetTokenAsync(email, token) != null;
            return View(model);
        }

        [ValidateAntiForgeryToken]
        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            var user = await FindUserWithValidResetTokenAsync(model.Email, model.Token);
            if (user == null)
            {
                ViewBag.ResetTokenValid = false;
                ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired. Request a new link.");
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                ViewBag.ResetTokenValid = true;
                return View(model);
            }

            user.PasswordHash = HashPassword(model.Password);
            user.PasswordResetTokenHash = null;
            user.PasswordResetTokenExpiresAt = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Your password has been reset. Sign in with your new password.";
            return RedirectToAction(nameof(Login));
        }

        private string HashPassword(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password);
        }

        private bool VerifyPassword(string password, string hash)
        {
            if (IsBCryptHash(hash))
            {
                return BCrypt.Net.BCrypt.Verify(password, hash);
            }

            var expectedHash = Encoding.UTF8.GetBytes(HashLegacyPassword(password));
            var storedHash = Encoding.UTF8.GetBytes(hash);
            return expectedHash.Length == storedHash.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedHash, storedHash);
        }

        private static bool IsBCryptHash(string hash)
        {
            return hash.StartsWith("$2", StringComparison.Ordinal);
        }

        private static string HashLegacyPassword(string password)
        {
            return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
        }

        private static string HashResetToken(string token)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }

        private async Task<User?> FindUserWithValidResetTokenAsync(string email, string token)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(account =>
                    account.Email == email &&
                    account.IsActive &&
                    account.PasswordResetTokenHash != null &&
                    account.PasswordResetTokenExpiresAt > DateTime.UtcNow);

            if (user?.PasswordResetTokenHash == null)
            {
                return null;
            }

            var expectedHash = Convert.FromHexString(user.PasswordResetTokenHash);
            var providedHash = Convert.FromHexString(HashResetToken(token));
            return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash)
                ? user
                : null;
        }

        private async Task SendPasswordResetEmailAsync(string recipient, string resetUrl)
        {
            var settings = _configuration.GetSection("Email");
            var host = settings["SmtpHost"];
            var username = settings["Username"];
            var password = settings["Password"];
            var fromAddress = settings["FromAddress"];
            var publicBaseUrl = ResolvePublicBaseUrl(settings["PublicBaseUrl"]);

            if (string.IsNullOrWhiteSpace(host) ||
                string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(fromAddress))
            {
                throw new InvalidOperationException("Required SMTP settings are missing.");
            }

            var baseUri = new Uri(publicBaseUrl);

            if (!int.TryParse(settings["Port"], out var port) || port is < 1 or > 65535)
            {
                throw new InvalidOperationException("The SMTP port is missing or invalid.");
            }

            var applicationRoot = new Uri(baseUri.GetLeftPart(UriPartial.Authority) + "/");
            var absoluteResetUrl = new Uri(
                applicationRoot,
                $"{Request.PathBase}{resetUrl}").AbsoluteUri;
            using var message = new MailMessage
            {
                From = new MailAddress(
                    fromAddress,
                    settings["FromName"] ?? "Tsedey Bank User Access System"),
                Subject = "Reset your password",
                Body = $"Use this link within 30 minutes to reset your password:\n\n{absoluteResetUrl}\n\nIf you did not request this, you can ignore this email.",
                IsBodyHtml = false
            };
            message.To.Add(recipient);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(username, password)
            };

            await client.SendMailAsync(message);
        }

        private string ResolvePublicBaseUrl(string? configuredUrl)
        {
            var renderUrl = _configuration["RENDER_EXTERNAL_URL"];
            var publicBaseUrl = configuredUrl;
            var configuredUrlIsLoopback =
                Uri.TryCreate(configuredUrl, UriKind.Absolute, out var configuredUri) &&
                configuredUri.IsLoopback;

            if (string.IsNullOrWhiteSpace(publicBaseUrl))
            {
                publicBaseUrl = renderUrl;
            }
            else if (configuredUrlIsLoopback &&
                     !string.IsNullOrWhiteSpace(renderUrl))
            {
                publicBaseUrl = renderUrl;
            }

            if (_environment.IsDevelopment() &&
                string.IsNullOrWhiteSpace(renderUrl) &&
                (string.IsNullOrWhiteSpace(configuredUrl) || configuredUrlIsLoopback) &&
                Uri.TryCreate(
                    $"{Request.Scheme}://{Request.Host}",
                    UriKind.Absolute,
                    out var requestUri) &&
                requestUri.IsLoopback &&
                (requestUri.Scheme == Uri.UriSchemeHttps || requestUri.Scheme == Uri.UriSchemeHttp))
            {
                return requestUri.GetLeftPart(UriPartial.Authority);
            }

            if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri) ||
                (baseUri.Scheme != Uri.UriSchemeHttps && baseUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException("The public application URL is missing or invalid.");
            }

            if (baseUri.IsLoopback && !_environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Email:PublicBaseUrl must use the public application URL outside development.");
            }

            return baseUri.GetLeftPart(UriPartial.Authority);
        }

        private async Task ClearPasswordResetTokenAsync(User user)
        {
            user.PasswordResetTokenHash = null;
            user.PasswordResetTokenExpiresAt = null;
            await _context.SaveChangesAsync();
        }

        private async Task PopulateRegistrationBranchesAsync()
        {
            ViewBag.Branches = await _context.Branches
                .OrderBy(branch => branch.BranchCode)
                .ToListAsync();
        }
    }
}
