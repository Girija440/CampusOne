using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UserManagementController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public UserManagementController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users
                .OrderByDescending(u => u.CreatedAt)
                .ToListAsync();

            var items = new List<UserManagementItemViewModel>(users.Count);
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                items.Add(new UserManagementItemViewModel
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Email = user.Email ?? string.Empty,
                    Mobile = user.PhoneNumber,
                    Role = roles.FirstOrDefault() ?? "Parent",
                    IsActive = user.IsActive,
                    MustChangePassword = user.MustChangePassword,
                    CreatedAt = user.CreatedAt
                });
            }

            return View(new UserManagementPageViewModel
            {
                Users = items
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
