using System.Security.Claims;
using System.Text;
using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context,
            IEmailService emailService,
            ILogger<AccountController> logger)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        // =====================================
        // LOGIN - GET
        // =====================================

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            ViewData["ReturnUrl"] = returnUrl;
            ViewData["GoogleEnabled"] = await IsGoogleProviderConfiguredAsync();
            return View(new LoginViewModel());
        }

        // =====================================
        // LOGIN - POST
        // =====================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            ViewData["GoogleEnabled"] = await IsGoogleProviderConfiguredAsync();

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);

            if (user == null || !user.IsActive)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                _logger.LogInformation("User {UserId} signed in.", user.Id);

                if (user.MustChangePassword)
                {
                    TempData["WarningMessage"] = "Please update your temporary password before continuing.";
                    return RedirectToAction(nameof(ChangePassword));
                }

                if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return LocalRedirect(returnUrl);
                }

                return RedirectToAction("Index", "Dashboard");
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("User account {UserId} locked out.", user.Id);
                ModelState.AddModelError(
                    string.Empty,
                    "Your account is temporarily locked due to multiple failed sign-in attempts. Please try again later.");
                return View(model);
            }

            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        // =====================================
        // REGISTER - GET
        // =====================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            return View(new RegisterViewModel());
        }

        // =====================================
        // REGISTER - POST
        // =====================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var fullName = model.FullName.Trim();
            var mobile = model.Mobile.Trim();

            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser != null)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "An account with this email address already exists.");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                PhoneNumber = mobile,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(user, model.Password);
            if (!createResult.Succeeded)
            {
                foreach (var error in createResult.Errors)
                {
                    if (error.Code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase))
                    {
                        ModelState.AddModelError(
                            nameof(model.Email),
                            "An account with this email address already exists.");
                    }
                    else
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                }

                return View(model);
            }

            // Public registrations always receive a non-administrative default role.
            const string defaultRole = "Parent";
            if (!await _roleManager.RoleExistsAsync(defaultRole))
            {
                await _roleManager.CreateAsync(new IdentityRole(defaultRole));
            }

            var roleResult = await _userManager.AddToRoleAsync(user, defaultRole);
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError(string.Empty, "Unable to complete registration. Please try again.");
                return View(model);
            }

            try
            {
                var existingParent = await _context.Parents
                    .FirstOrDefaultAsync(p => p.UserId == user.Id || p.Email == email);

                if (existingParent == null)
                {
                    _context.Parents.Add(new Parent
                    {
                        FullName = fullName,
                        Mobile = mobile,
                        Email = email,
                        UserId = user.Id
                    });
                }
                else
                {
                    existingParent.UserId = user.Id;
                    if (string.IsNullOrWhiteSpace(existingParent.FullName))
                    {
                        existingParent.FullName = fullName;
                    }
                    if (string.IsNullOrWhiteSpace(existingParent.Mobile))
                    {
                        existingParent.Mobile = mobile;
                    }
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to persist Parent profile for registered user {UserId}. Rolling back user.", user.Id);
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError(string.Empty, "Unable to save parent profile. Please try again.");
                return View(model);
            }

            _logger.LogInformation("New user account {UserId} registered with linked Parent profile.", user.Id);
            TempData["SuccessMessage"] = "Your parent account has been created. Please sign in to continue.";
            return RedirectToAction(nameof(Login));
        }

        // =====================================
        // PROFILE & PASSWORD MANAGEMENT
        // =====================================

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "User";
            var logins = await _userManager.GetLoginsAsync(user);
            var vm = new ProfileViewModel
            {
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                Role = role,
                CreatedAt = user.CreatedAt,
                IsGoogleLinked = logins.Any(l => string.Equals(l.LoginProvider, "Google", StringComparison.OrdinalIgnoreCase)),
                IsGoogleConfigured = await IsGoogleProviderConfiguredAsync(),
                HasLocalPassword = await _userManager.HasPasswordAsync(user)
            };

            if (role == "Teacher")
            {
                var teacher = await _context.Teachers
                    .FirstOrDefaultAsync(t => t.UserId == user.Id || t.Email == user.Email);
                if (teacher != null)
                {
                    vm.IdentifierLabel = "Employee Number";
                    vm.IdentifierValue = teacher.EmployeeNumber;
                    vm.SecondaryLabel = "Designation";
                    vm.SecondaryValue = teacher.Designation;

                    var ctSections = await _context.Sections
                        .Include(s => s.AcademicClass)
                        .Include(s => s.AcademicGroup)
                        .Where(s => s.ClassTeacherId == teacher.Id && s.IsActive)
                        .ToListAsync();
                    var ctLines = ctSections.Select(s => s.AcademicGroup != null
                        ? $"Class Teacher: {s.AcademicClass?.Name} – {s.AcademicGroup.Name} – {s.Name} Section"
                        : $"Class Teacher: {s.AcademicClass?.Name} – {s.Name} Section");

                    var assignments = await _context.TeacherAssignments
                        .Include(a => a.AcademicClass)
                        .Include(a => a.AcademicGroup)
                        .Include(a => a.Section)
                        .Include(a => a.Subject)
                        .Where(a => a.TeacherId == teacher.Id)
                        .ToListAsync();
                    var subLines = assignments
                        .Select(a => a.AcademicGroup != null
                            ? $"Subject: {a.AcademicClass?.Name} ({a.AcademicGroup.Name}) – {a.Subject?.Name}"
                            : $"Subject: {a.AcademicClass?.Name} – {a.Subject?.Name} ({a.Section?.Name ?? "All Sections"})");

                    vm.LinkedRecords = ctLines.Concat(subLines).ToList();
                }
            }
            else if (role == "Student")
            {
                var student = await _context.Students
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Include(s => s.Section)
                        .ThenInclude(sec => sec!.ClassTeacher)
                    .FirstOrDefaultAsync(s => s.UserId == user.Id || s.Email == user.Email);
                if (student != null)
                {
                    vm.IdentifierLabel = "Admission Number";
                    vm.IdentifierValue = student.AdmissionNumber;
                    vm.SecondaryLabel = "Standard / Stream / Section";
                    var streamPart = student.AcademicGroup != null ? $" ({student.AcademicGroup.Name})" : string.Empty;
                    vm.SecondaryValue = $"{student.AcademicClass?.Name ?? "-"}{streamPart} / {student.Section?.Name ?? "-"}";

                    var records = new List<string>
                    {
                        $"Class Teacher: {student.Section?.ClassTeacher?.FullName ?? "Unassigned"}"
                    };

                    var subjectList = student.AcademicGroupId.HasValue
                        ? await _context.AcademicGroupSubjects
                            .Include(gs => gs.Subject)
                            .Where(gs => gs.AcademicGroupId == student.AcademicGroupId.Value && gs.Subject != null && gs.Subject.IsActive)
                            .Select(gs => gs.Subject!)
                            .OrderBy(s => s.Name)
                            .ToListAsync()
                        : await _context.Subjects
                            .Where(s => s.AcademicClassId == student.AcademicClassId && s.IsActive)
                            .OrderBy(s => s.Name)
                            .ToListAsync();

                    var subjectTeachers = await _context.TeacherAssignments
                        .Include(ta => ta.Teacher)
                        .Where(ta => ta.AcademicClassId == student.AcademicClassId &&
                                     (!ta.SectionId.HasValue || ta.SectionId == student.SectionId))
                        .ToListAsync();

                    foreach (var sub in subjectList)
                    {
                        var tName = subjectTeachers
                            .FirstOrDefault(ta => ta.SubjectId == sub.Id)?.Teacher?.FullName;
                        records.Add(tName != null
                            ? $"Subject: {sub.Name} — Teacher: {tName}"
                            : $"Subject: {sub.Name}");
                    }
                    vm.LinkedRecords = records;
                }
            }
            else if (role == "Parent")
            {
                var parent = await _context.Parents
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.AcademicClass)
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.AcademicGroup)
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.Section)
                                .ThenInclude(sec => sec!.ClassTeacher)
                    .FirstOrDefaultAsync(p => p.UserId == user.Id || p.Email == user.Email);
                if (parent != null)
                {
                    vm.IdentifierLabel = "Guardian Contact";
                    vm.IdentifierValue = parent.Mobile;
                    vm.SecondaryLabel = "Linked Children";
                    vm.SecondaryValue = parent.StudentParents.Count.ToString();
                    vm.LinkedRecords = parent.StudentParents
                        .Where(sp => sp.Student != null)
                        .Select(sp =>
                        {
                            var st = sp.Student!;
                            var streamPart = st.AcademicGroup != null ? $" – {st.AcademicGroup.Name}" : string.Empty;
                            var ct = st.Section?.ClassTeacher?.FullName ?? "Unassigned";
                            return $"{st.FirstName} {st.LastName} ({st.AdmissionNumber} · {st.AcademicClass?.Name ?? "-"}{streamPart} · {st.Section?.Name ?? "-"} Section · Class Teacher: {ct})";
                        })
                        .ToList();
                }
            }

            return View(vm);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> ChangePassword()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            return View(new ChangePasswordViewModel
            {
                IsForcedChange = user.MustChangePassword
            });
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            if (user.MustChangePassword)
            {
                user.MustChangePassword = false;
                await _userManager.UpdateAsync(user);
            }

            await _signInManager.RefreshSignInAsync(user);
            TempData["SuccessMessage"] = "Your password has been updated successfully.";
            return RedirectToAction("Index", "Dashboard");
        }

        // =====================================
        // GOOGLE OAUTH 2.0 EXTERNAL AUTHENTICATION
        // =====================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExternalLogin(string provider, string? returnUrl = null)
        {
            if (!string.Equals(provider, "Google", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Unsupported sign-in provider.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            if (!await IsGoogleProviderConfiguredAsync())
            {
                TempData["WarningMessage"] = "Google Sign-In is not configured yet in this environment. Please sign in with your email and password or configure Google OAuth credentials.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Account", new { returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties("Google", redirectUrl);
            return Challenge(properties, "Google");
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
        {
            var safeReturnUrl = (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                ? returnUrl
                : Url.Action("Index", "Dashboard")!;

            if (!string.IsNullOrWhiteSpace(remoteError))
            {
                _logger.LogWarning("External authentication callback returned remoteError={Error}.", remoteError);
                TempData["WarningMessage"] = "Google sign-in was cancelled or could not be completed. Please try again.";
                return RedirectToAction(nameof(Login), new { returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
            }

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                TempData["ErrorMessage"] = "Unable to retrieve Google sign-in details. Please try again.";
                return RedirectToAction(nameof(Login), new { returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
            }

            // 1. Check if this Google external login is already explicitly linked to an account
            var linkedUser = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            if (linkedUser != null)
            {
                if (!linkedUser.IsActive)
                {
                    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    TempData["ErrorMessage"] = "Your CampusOne account is currently inactive. Please contact the school administrator.";
                    return RedirectToAction(nameof(Login));
                }

                var signInResult = await _signInManager.ExternalLoginSignInAsync(
                    info.LoginProvider,
                    info.ProviderKey,
                    isPersistent: false,
                    bypassTwoFactor: true);

                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

                if (signInResult.Succeeded)
                {
                    _logger.LogInformation("User {UserId} signed in via {Provider}.", linkedUser.Id, info.LoginProvider);
                    if (linkedUser.MustChangePassword)
                    {
                        TempData["WarningMessage"] = "Please update your temporary password before continuing.";
                        return RedirectToAction(nameof(ChangePassword));
                    }
                    return LocalRedirect(safeReturnUrl);
                }

                if (signInResult.IsLockedOut)
                {
                    TempData["ErrorMessage"] = "Your account is temporarily locked due to multiple failed sign-in attempts. Please try again later.";
                    return RedirectToAction(nameof(Login));
                }

                TempData["ErrorMessage"] = "Google sign-in could not be completed. Please try again.";
                return RedirectToAction(nameof(Login));
            }

            // 2. Validate Google-verified email claim
            var emailVerifiedClaim = info.Principal.FindFirstValue("email_verified");
            if (string.Equals(emailVerifiedClaim, "false", StringComparison.OrdinalIgnoreCase))
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "Your Google account email address must be verified before signing in.";
                return RedirectToAction(nameof(Login));
            }

            var email = info.Principal.FindFirstValue(ClaimTypes.Email)?.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "Google did not provide a valid email address for your account.";
                return RedirectToAction(nameof(Login));
            }

            // 3. Existing CampusOne account with same email -> DO NOT auto-link; require explicit password verification!
            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser != null)
            {
                if (!existingUser.IsActive)
                {
                    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    TempData["ErrorMessage"] = "The CampusOne account associated with this email is currently inactive.";
                    return RedirectToAction(nameof(Login));
                }

                return RedirectToAction(nameof(LinkGoogleAccount), new { returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
            }

            // 4. First-time Google user -> approved non-privileged public registration policy (Parent role only)
            const string defaultRole = "Parent";
            if (!await _roleManager.RoleExistsAsync(defaultRole))
            {
                await _roleManager.CreateAsync(new IdentityRole(defaultRole));
            }

            var displayName = info.Principal.FindFirstValue(ClaimTypes.Name)?.Trim();
            var newUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = string.IsNullOrWhiteSpace(displayName) ? email.Split('@')[0] : displayName,
                IsActive = true,
                EmailConfirmed = true,
                MustChangePassword = false,
                CreatedAt = DateTime.UtcNow
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var createResult = await _userManager.CreateAsync(newUser);
                if (!createResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    TempData["ErrorMessage"] = "Unable to create your CampusOne account. Please try standard registration or contact support.";
                    return RedirectToAction(nameof(Login));
                }

                var roleResult = await _userManager.AddToRoleAsync(newUser, defaultRole);
                if (!roleResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    TempData["ErrorMessage"] = "Unable to assign your default portal role. Please contact support.";
                    return RedirectToAction(nameof(Login));
                }

                var loginResult = await _userManager.AddLoginAsync(newUser, info);
                if (!loginResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    TempData["ErrorMessage"] = "Unable to complete Google sign-in linking. Please try again.";
                    return RedirectToAction(nameof(Login));
                }

                var existingParent = await _context.Parents
                    .FirstOrDefaultAsync(p => p.UserId == newUser.Id || p.Email == email);

                if (existingParent == null)
                {
                    _context.Parents.Add(new Parent
                    {
                        FullName = newUser.FullName,
                        Mobile = "9000000000",
                        Email = email,
                        UserId = newUser.Id,
                        IsActive = true
                    });
                }
                else
                {
                    existingParent.UserId = newUser.Id;
                    if (string.IsNullOrWhiteSpace(existingParent.FullName))
                    {
                        existingParent.FullName = newUser.FullName;
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Failed during first-time Google user creation.");
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "An unexpected error occurred while creating your account. Please try again.";
                return RedirectToAction(nameof(Login));
            }

            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            await _signInManager.SignInAsync(newUser, isPersistent: false);
            _logger.LogInformation("Created new Parent user {UserId} via Google OAuth.", newUser.Id);
            TempData["SuccessMessage"] = "Welcome to CampusOne! Your parent account has been created with Google.";
            return LocalRedirect(safeReturnUrl);
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> LinkGoogleAccount(string? returnUrl = null)
        {
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                TempData["WarningMessage"] = "Your Google verification session expired. Please click Continue with Google again.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            var email = info.Principal.FindFirstValue(ClaimTypes.Email)?.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "Unable to verify email address from Google.";
                return RedirectToAction(nameof(Login));
            }

            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser == null)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                return RedirectToAction(nameof(Login));
            }

            return View(new LinkGoogleAccountViewModel
            {
                Email = existingUser.Email ?? email,
                ProviderDisplayName = info.ProviderDisplayName ?? "Google",
                ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkGoogleAccount(LinkGoogleAccountViewModel model)
        {
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                TempData["WarningMessage"] = "Your Google verification session expired. Please try again.";
                return RedirectToAction(nameof(Login), new { returnUrl = model.ReturnUrl });
            }

            var externalEmail = info.Principal.FindFirstValue(ClaimTypes.Email)?.Trim();
            if (string.IsNullOrWhiteSpace(externalEmail))
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "Google did not supply a verified email address.";
                return RedirectToAction(nameof(Login));
            }

            model.Email = externalEmail;
            model.ProviderDisplayName = info.ProviderDisplayName ?? "Google";

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var existingUser = await _userManager.FindByEmailAsync(externalEmail);
            if (existingUser == null || !existingUser.IsActive)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "The matching CampusOne account is unavailable or inactive.";
                return RedirectToAction(nameof(Login));
            }

            var passwordCheck = await _signInManager.CheckPasswordSignInAsync(
                existingUser,
                model.Password,
                lockoutOnFailure: true);

            if (passwordCheck.IsLockedOut)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "Your account is temporarily locked due to multiple failed password attempts.";
                return RedirectToAction(nameof(Login));
            }

            if (!passwordCheck.Succeeded)
            {
                ModelState.AddModelError(nameof(model.Password), "Incorrect CampusOne password. Your Google account was not linked.");
                return View(model);
            }

            var alreadyLinkedElsewhere = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            if (alreadyLinkedElsewhere != null && alreadyLinkedElsewhere.Id != existingUser.Id)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "This Google account is already linked to a different CampusOne account.";
                return RedirectToAction(nameof(Login));
            }

            if (alreadyLinkedElsewhere == null)
            {
                var addLoginResult = await _userManager.AddLoginAsync(existingUser, info);
                if (!addLoginResult.Succeeded)
                {
                    ModelState.AddModelError(string.Empty, "Unable to link your Google account right now. Please try again.");
                    return View(model);
                }
            }

            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            await _signInManager.SignInAsync(existingUser, isPersistent: false);
            _logger.LogInformation("User {UserId} verified ownership via password and linked Google login.", existingUser.Id);

            if (existingUser.MustChangePassword)
            {
                TempData["WarningMessage"] = "Google linked! Please update your temporary password before continuing.";
                return RedirectToAction(nameof(ChangePassword));
            }

            TempData["SuccessMessage"] = "Your Google account has been securely linked to CampusOne.";
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelGoogleLink()
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            TempData["WarningMessage"] = "Google account linking was cancelled.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ExternalLoginFailure(string? reason = null)
        {
            if (string.Equals(reason, "cancelled", StringComparison.OrdinalIgnoreCase))
            {
                TempData["WarningMessage"] = "Google sign-in was cancelled. You can try again or sign in with email and password.";
            }
            else
            {
                TempData["ErrorMessage"] = "Google sign-in could not be completed. Please try again or use your CampusOne credentials.";
            }

            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction(nameof(Profile));
            }

            return RedirectToAction(nameof(Login));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkExternalLogin()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            if (!await IsGoogleProviderConfiguredAsync())
            {
                TempData["WarningMessage"] = "Google OAuth credentials are not configured on this environment.";
                return RedirectToAction(nameof(Profile));
            }

            var redirectUrl = Url.Action(nameof(LinkExternalLoginCallback), "Account");
            var properties = _signInManager.ConfigureExternalAuthenticationProperties("Google", redirectUrl, user.Id);
            return Challenge(properties, "Google");
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> LinkExternalLoginCallback()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var info = await _signInManager.GetExternalLoginInfoAsync(user.Id);
            if (info == null)
            {
                TempData["ErrorMessage"] = "Unable to verify Google login details. Please try again.";
                return RedirectToAction(nameof(Profile));
            }

            var externalEmail = info.Principal.FindFirstValue(ClaimTypes.Email)?.Trim();
            if (string.IsNullOrWhiteSpace(externalEmail) ||
                !string.Equals(externalEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "The selected Google account email does not match your CampusOne account email.";
                return RedirectToAction(nameof(Profile));
            }

            var existingOwner = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            if (existingOwner != null && existingOwner.Id != user.Id)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["ErrorMessage"] = "This Google account is already linked to another user.";
                return RedirectToAction(nameof(Profile));
            }

            if (existingOwner == null)
            {
                var result = await _userManager.AddLoginAsync(user, info);
                if (!result.Succeeded)
                {
                    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    TempData["ErrorMessage"] = "Unable to link Google login to your profile.";
                    return RedirectToAction(nameof(Profile));
                }
            }

            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            TempData["SuccessMessage"] = "Your Google account is now linked to your CampusOne profile.";
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnlinkGoogleLogin()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            if (!await _userManager.HasPasswordAsync(user))
            {
                TempData["ErrorMessage"] = "Please set a local password before unlinking your Google sign-in method.";
                return RedirectToAction(nameof(Profile));
            }

            var logins = await _userManager.GetLoginsAsync(user);
            var googleLogin = logins.FirstOrDefault(l => string.Equals(l.LoginProvider, "Google", StringComparison.OrdinalIgnoreCase));
            if (googleLogin != null)
            {
                var res = await _userManager.RemoveLoginAsync(user, googleLogin.LoginProvider, googleLogin.ProviderKey);
                TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Succeeded
                    ? "Google account unlinked from your profile."
                    : "Unable to unlink Google account.";
            }

            return RedirectToAction(nameof(Profile));
        }

        private async Task<bool> IsGoogleProviderConfiguredAsync()
        {
            var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
            return schemes.Any(s => string.Equals(s.Name, "Google", StringComparison.OrdinalIgnoreCase));
        }

        // =====================================
        // FORGOT & RESET PASSWORD
        // =====================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            return View(new ForgotPasswordViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);

            if (user != null && user.IsActive)
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

                var config = HttpContext?.RequestServices.GetService<IConfiguration>();
                var publicBaseUrl = config?["EmailSettings:PublicBaseUrl"]?.Trim().TrimEnd('/');
                string? resetUrl;

                if (!string.IsNullOrWhiteSpace(publicBaseUrl) &&
                    Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri))
                {
                    var relativePath = Url.Action(
                        nameof(ResetPassword),
                        "Account",
                        new { email = user.Email, code = encodedToken });
                    resetUrl = string.IsNullOrWhiteSpace(relativePath)
                        ? null
                        : new Uri(baseUri, relativePath).ToString();
                }
                else
                {
                    var effectiveScheme = Request.IsHttps ||
                        Request.Host.Host.EndsWith(".onrender.com", StringComparison.OrdinalIgnoreCase)
                            ? "https"
                            : Request.Scheme;

                    resetUrl = Url.Action(
                        nameof(ResetPassword),
                        "Account",
                        new { email = user.Email, code = encodedToken },
                        effectiveScheme,
                        Request.Host.Value);
                }

                if (string.IsNullOrWhiteSpace(resetUrl))
                {
                    _logger.LogError("Could not generate password reset URL for user {UserId}.", user.Id);
                    TempData["ErrorMessage"] = "We could not prepare the password reset link right now. Please try again later.";
                    return RedirectToAction(nameof(ForgotPassword));
                }

                var emailSent = await _emailService.SendPasswordResetEmailAsync(
                    user.Email!,
                    user.FullName,
                    resetUrl,
                    HttpContext?.RequestAborted ?? CancellationToken.None);
                if (!emailSent)
                {
                    _logger.LogWarning("Password reset email delivery failed for user {UserId}.", user.Id);
                    TempData["ErrorMessage"] = "We could not send the password reset email right now due to an email delivery error. Please try again later or contact your administrator.";
                    return RedirectToAction(nameof(ForgotPassword));
                }

                _logger.LogInformation("Password reset email dispatched for user {UserId}.", user.Id);
            }

            // Generic confirmation prevents account enumeration regardless of email existence.
            TempData["ForgotPasswordSubmitted"] = "true";
            TempData["SuccessMessage"] = "If an active account is registered with that email address, a password reset link has been sent. Please check your inbox.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string? code = null, string? email = null)
        {
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(email))
            {
                ViewData["InvalidLink"] = true;
                return View(new ResetPasswordViewModel());
            }

            return View(new ResetPasswordViewModel
            {
                Code = code,
                Email = email.Trim()
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Code));
            }
            catch (FormatException)
            {
                ModelState.AddModelError(string.Empty, "This password reset link is invalid or corrupted. Please request a new password reset.");
                return View(model);
            }

            var email = model.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null || !user.IsActive)
            {
                // Identical error message avoids revealing account status or existence.
                ModelState.AddModelError(string.Empty, "This password reset link is invalid or has expired. Please request a new password reset.");
                return View(model);
            }

            var result = await _userManager.ResetPasswordAsync(user, decodedToken, model.Password);
            if (result.Succeeded)
            {
                if (user.MustChangePassword)
                {
                    user.MustChangePassword = false;
                    await _userManager.UpdateAsync(user);
                }

                _logger.LogInformation("Password reset completed successfully for user {UserId}.", user.Id);
                TempData["SuccessMessage"] = "Your password has been reset successfully. Please sign in with your new password.";
                return RedirectToAction(nameof(Login));
            }

            foreach (var error in result.Errors)
            {
                if (string.Equals(error.Code, "InvalidToken", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(string.Empty, "This password reset link is invalid or has expired. Please request a new password reset.");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }

            return View(model);
        }

        // =====================================
        // LOGOUT - POST
        // =====================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return RedirectToAction(nameof(Login));
        }

        // =====================================
        // ACCESS DENIED - GET
        // =====================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}
