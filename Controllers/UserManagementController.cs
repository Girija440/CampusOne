using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CampusOne.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UserManagementController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IAdminPasswordResetService _adminPasswordResetService;

        public UserManagementController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IAdminPasswordResetService adminPasswordResetService)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _adminPasswordResetService = adminPasswordResetService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search = null, string? requestStatus = null)
        {
            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var normalizedStatus = string.IsNullOrWhiteSpace(requestStatus) ? "All" : requestStatus.Trim();

            var summaries = await _adminPasswordResetService.SearchUsersAsync(search, ct);
            var resetRequests = await _adminPasswordResetService.GetResetRequestsAsync(normalizedStatus, search, ct);
            var pendingCount = await _adminPasswordResetService.GetPendingRequestCountAsync(ct);
            var auditLogs = await _adminPasswordResetService.GetRecentAuditLogsAsync(25, ct);

            var items = summaries.Select(s => new UserManagementItemViewModel
            {
                Id = s.UserId,
                FullName = s.FullName,
                Email = s.Email,
                Mobile = s.Mobile,
                Role = s.Role,
                StudentId = s.StudentId,
                EmployeeNumber = s.EmployeeNumber,
                IsActive = s.IsActive,
                MustChangePassword = s.MustChangePassword,
                CreatedAt = s.CreatedAt,
                ActiveResetCodeCount = s.ActiveResetCodeCount
            }).ToList();

            return View(new UserManagementPageViewModel
            {
                SearchTerm = search?.Trim(),
                RequestStatusFilter = normalizedStatus,
                PendingResetRequestCount = pendingCount,
                ResetRequests = resetRequests.ToList(),
                Users = items,
                RecentAuditLogs = auditLogs.ToList()
            });
        }

        [HttpGet]
        public async Task<IActionResult> ReviewResetRequest(int id)
        {
            var detail = await _adminPasswordResetService.GetResetRequestDetailsAsync(
                id,
                HttpContext?.RequestAborted ?? CancellationToken.None);

            if (detail == null)
            {
                TempData["ErrorMessage"] = "Password reset request was not found.";
                return RedirectToAction(nameof(Index));
            }

            return View(new ReviewResetRequestViewModel
            {
                Request = detail,
                ReviewNotes = detail.ReviewNotes
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveResetRequest(int requestId, bool confirmIdentityVerified, string? reviewNotes)
        {
            var adminUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(adminUserId))
            {
                return Challenge();
            }

            if (!confirmIdentityVerified)
            {
                TempData["ErrorMessage"] = "You must confirm that you have verified the user's identity before approving.";
                return RedirectToAction(nameof(ReviewResetRequest), new { id = requestId });
            }

            var res = await _adminPasswordResetService.ApproveResetRequestAsync(
                requestId,
                adminUserId,
                reviewNotes,
                HttpContext?.Connection.RemoteIpAddress?.ToString(),
                HttpContext?.RequestAborted ?? CancellationToken.None);

            TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message ?? "Unable to approve request.";
            return RedirectToAction(nameof(ReviewResetRequest), new { id = requestId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectResetRequest(int requestId, string? reviewNotes)
        {
            var adminUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(adminUserId))
            {
                return Challenge();
            }

            var res = await _adminPasswordResetService.RejectResetRequestAsync(
                requestId,
                adminUserId,
                reviewNotes,
                HttpContext?.Connection.RemoteIpAddress?.ToString(),
                HttpContext?.RequestAborted ?? CancellationToken.None);

            TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message ?? "Unable to reject request.";
            return RedirectToAction(nameof(ReviewResetRequest), new { id = requestId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateCodeForRequest(int requestId)
        {
            var adminUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(adminUserId))
            {
                return Challenge();
            }

            var ct = HttpContext?.RequestAborted ?? CancellationToken.None;
            var detail = await _adminPasswordResetService.GetResetRequestDetailsAsync(requestId, ct);
            if (detail == null || detail.TargetUser == null)
            {
                TempData["ErrorMessage"] = "Password reset request or target user was not found.";
                return RedirectToAction(nameof(Index));
            }

            var res = await _adminPasswordResetService.GenerateCodeForRequestAsync(
                requestId,
                adminUserId,
                HttpContext?.Connection.RemoteIpAddress?.ToString(),
                ct);

            if (!res.Succeeded || string.IsNullOrWhiteSpace(res.PlainTextCode) || !res.ExpiresAtUtc.HasValue)
            {
                TempData["ErrorMessage"] = res.ErrorMessage ?? "Unable to generate a one-time reset code.";
                return RedirectToAction(nameof(ReviewResetRequest), new { id = requestId });
            }

            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";

            return View("ResetCodeIssued", new ResetCodeIssuedViewModel
            {
                TargetFullName = detail.TargetUser.FullName,
                TargetEmail = detail.TargetUser.Email,
                TargetRole = detail.TargetUser.Role,
                TargetStudentId = detail.TargetUser.StudentId,
                PlainTextCode = res.PlainTextCode,
                ExpiresAtUtc = res.ExpiresAtUtc.Value,
                RevokedPreviousCount = res.RevokedPreviousCount
            });
        }

        [HttpGet]
        public async Task<IActionResult> IssueResetCode(string id)
        {
            var summary = await _adminPasswordResetService.GetUserSummaryAsync(
                id,
                HttpContext?.RequestAborted ?? CancellationToken.None);

            if (summary == null)
            {
                TempData["ErrorMessage"] = "User account was not found.";
                return RedirectToAction(nameof(Index));
            }

            if (!summary.IsActive)
            {
                TempData["ErrorMessage"] = "Cannot issue a password reset code for an inactive account.";
                return RedirectToAction(nameof(Index));
            }

            return View(new ConfirmResetCodeViewModel
            {
                UserId = summary.UserId,
                TargetUser = summary
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> IssueResetCode(ConfirmResetCodeViewModel model)
        {
            var summary = await _adminPasswordResetService.GetUserSummaryAsync(
                model.UserId,
                HttpContext?.RequestAborted ?? CancellationToken.None);

            if (summary == null)
            {
                TempData["ErrorMessage"] = "User account was not found.";
                return RedirectToAction(nameof(Index));
            }

            model.TargetUser = summary;

            if (!model.ConfirmIdentityVerified)
            {
                ModelState.AddModelError(
                    nameof(model.ConfirmIdentityVerified),
                    "You must confirm that you have verified this user's identity before generating a reset code.");
                return View(model);
            }

            var adminUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(adminUserId))
            {
                return Challenge();
            }

            var result = await _adminPasswordResetService.GenerateResetCodeAsync(
                summary.UserId,
                adminUserId,
                HttpContext?.Connection.RemoteIpAddress?.ToString(),
                HttpContext?.RequestAborted ?? CancellationToken.None);

            if (!result.Succeeded || string.IsNullOrWhiteSpace(result.PlainTextCode) || !result.ExpiresAtUtc.HasValue)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to generate a reset code.");
                return View(model);
            }

            // Prevent browser/proxy caching of the single-view plain-text reset code
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";

            return View("ResetCodeIssued", new ResetCodeIssuedViewModel
            {
                TargetFullName = summary.FullName,
                TargetEmail = summary.Email,
                TargetRole = summary.Role,
                TargetStudentId = summary.StudentId,
                PlainTextCode = result.PlainTextCode,
                ExpiresAtUtc = result.ExpiresAtUtc.Value,
                RevokedPreviousCount = result.RevokedPreviousCount
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User account was not found.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.Equals(user.Id, currentUserId, StringComparison.Ordinal))
            {
                TempData["ErrorMessage"] = "You cannot deactivate your own active administrator account.";
                return RedirectToAction(nameof(Index));
            }

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded && !user.IsActive)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
                ? $"Account '{user.Email}' has been {(user.IsActive ? "activated" : "deactivated")}."
                : "Unable to update account status.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRole(string id, string role)
        {
            var allowedRoles = new[] { "Admin", "Teacher", "Parent", "Student" };
            if (!allowedRoles.Contains(role))
            {
                TempData["ErrorMessage"] = "Selected role is not valid.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User account was not found.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.Equals(user.Id, currentUserId, StringComparison.Ordinal) && role != "Admin")
            {
                TempData["ErrorMessage"] = "You cannot remove your own Administrator role.";
                return RedirectToAction(nameof(Index));
            }

            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new IdentityRole(role));
            }

            var existingRoles = await _userManager.GetRolesAsync(user);
            if (existingRoles.Count > 0)
            {
                await _userManager.RemoveFromRolesAsync(user, existingRoles);
            }

            var addResult = await _userManager.AddToRoleAsync(user, role);
            if (addResult.Succeeded)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }
            TempData[addResult.Succeeded ? "SuccessMessage" : "ErrorMessage"] = addResult.Succeeded
                ? $"Updated role for '{user.Email}' to {role}."
                : "Unable to assign selected role.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetTemporaryPassword(string id, string temporaryPassword)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User account was not found.";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(temporaryPassword) || temporaryPassword.Length < 8)
            {
                TempData["ErrorMessage"] = "Temporary password must be at least 8 characters long and meet password complexity rules.";
                return RedirectToAction(nameof(Index));
            }

            foreach (var validator in _userManager.PasswordValidators)
            {
                var valRes = await validator.ValidateAsync(_userManager, user, temporaryPassword);
                if (!valRes.Succeeded)
                {
                    TempData["ErrorMessage"] = string.Join(" ", valRes.Errors.Select(e => e.Description));
                    return RedirectToAction(nameof(Index));
                }
            }

            if (await _userManager.HasPasswordAsync(user))
            {
                var removeRes = await _userManager.RemovePasswordAsync(user);
                if (!removeRes.Succeeded)
                {
                    TempData["ErrorMessage"] = "Unable to reset password for this user.";
                    return RedirectToAction(nameof(Index));
                }
            }

            var addRes = await _userManager.AddPasswordAsync(user, temporaryPassword);
            if (!addRes.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(" ", addRes.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Index));
            }

            user.MustChangePassword = true;
            await _userManager.UpdateAsync(user);
            await _userManager.UpdateSecurityStampAsync(user);

            TempData["SuccessMessage"] = $"Temporary password set for '{user.Email}'. User will be required to change it on next sign-in.";
            return RedirectToAction(nameof(Index));
        }
    }
}
