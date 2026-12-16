using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    [Authorize]
    public class ParentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IAcademicService _academicService;
        private readonly IPortalUserResolver _portalResolver;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public ParentController(
            ApplicationDbContext context,
            IAcademicService academicService,
            IPortalUserResolver portalResolver,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _academicService = academicService;
            _portalResolver = portalResolver;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var parents = await _context.Parents
                .Include(p => p.StudentParents)
                    .ThenInclude(sp => sp.Student)
                .OrderBy(p => p.FullName)
                .ToListAsync();

            var model = parents.Select(p => new ParentViewModel
            {
                Id = p.Id,
                FullName = p.FullName,
                Mobile = p.Mobile,
                Email = p.Email,
                Occupation = p.Occupation,
                UserId = p.UserId,
                LinkedStudentsCount = p.StudentParents.Count,
                LinkedStudentSummaries = p.StudentParents
                    .Where(sp => sp.Student != null)
                    .Select(sp => $"{sp.Student!.FirstName} {sp.Student.LastName} ({sp.Relationship})")
                    .ToList()
            }).ToList();

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Students = await _context.Students
                .Include(s => s.AcademicClass)
                .OrderBy(s => s.FirstName)
                .ToListAsync();
            return View(new ParentViewModel());
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ParentViewModel model)
        {
            var wantsLogin = !string.IsNullOrWhiteSpace(model.TemporaryPassword);
            if (wantsLogin && string.IsNullOrWhiteSpace(model.Email))
            {
                ModelState.AddModelError(nameof(model.Email), "Email is required when creating a parent login account.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Students = await _context.Students.Include(s => s.AcademicClass).OrderBy(s => s.FirstName).ToListAsync();
                return View(model);
            }

            ApplicationUser? createdUser = null;
            string? linkedUserId = null;
            var email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();

            if (email != null)
            {
                var existingUser = await _userManager.FindByEmailAsync(email);
                if (existingUser != null)
                {
                    if (wantsLogin)
                    {
                        ModelState.AddModelError(nameof(model.Email), "An Identity user with this email already exists. Leave temporary password blank to link the existing account.");
                        ViewBag.Students = await _context.Students.Include(s => s.AcademicClass).OrderBy(s => s.FirstName).ToListAsync();
                        return View(model);
                    }

                    var alreadyLinkedToAnotherParent = await _context.Parents.AnyAsync(p => p.UserId == existingUser.Id);
                    if (alreadyLinkedToAnotherParent)
                    {
                        ModelState.AddModelError(nameof(model.Email), "This user account is already linked to another parent profile.");
                        ViewBag.Students = await _context.Students.Include(s => s.AcademicClass).OrderBy(s => s.FirstName).ToListAsync();
                        return View(model);
                    }

                    if (!await _userManager.IsInRoleAsync(existingUser, "Parent"))
                    {
                        if (!await _roleManager.RoleExistsAsync("Parent"))
                        {
                            await _roleManager.CreateAsync(new IdentityRole("Parent"));
                        }
                        await _userManager.AddToRoleAsync(existingUser, "Parent");
                    }

                    if (!existingUser.EmailConfirmed)
                    {
                        existingUser.EmailConfirmed = true;
                        await _userManager.UpdateAsync(existingUser);
                    }

                    linkedUserId = existingUser.Id;
                }
                else if (wantsLogin)
                {
                    createdUser = new ApplicationUser
                    {
                        UserName = email,
                        Email = email,
                        FullName = model.FullName.Trim(),
                        PhoneNumber = model.Mobile.Trim(),
                        IsActive = true,
                        EmailConfirmed = true,
                        MustChangePassword = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    var userRes = await _userManager.CreateAsync(createdUser, model.TemporaryPassword!);
                    if (!userRes.Succeeded)
                    {
                        foreach (var err in userRes.Errors) ModelState.AddModelError(string.Empty, err.Description);
                        ViewBag.Students = await _context.Students.Include(s => s.AcademicClass).OrderBy(s => s.FirstName).ToListAsync();
                        return View(model);
                    }

                    if (!await _roleManager.RoleExistsAsync("Parent"))
                    {
                        await _roleManager.CreateAsync(new IdentityRole("Parent"));
                    }

                    var roleRes = await _userManager.AddToRoleAsync(createdUser, "Parent");
                    if (!roleRes.Succeeded)
                    {
                        await _userManager.DeleteAsync(createdUser);
                        ModelState.AddModelError(string.Empty, "Unable to assign Parent role.");
                        ViewBag.Students = await _context.Students.Include(s => s.AcademicClass).OrderBy(s => s.FirstName).ToListAsync();
                        return View(model);
                    }

                    linkedUserId = createdUser.Id;
                }
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var parent = new Parent
                {
                    FullName = model.FullName.Trim(),
                    Mobile = model.Mobile.Trim(),
                    Email = email,
                    Occupation = string.IsNullOrWhiteSpace(model.Occupation) ? null : model.Occupation.Trim(),
                    UserId = linkedUserId
                };

                _context.Parents.Add(parent);
                await _context.SaveChangesAsync();

                if (model.StudentId.HasValue && model.StudentId.Value > 0)
                {
                    var studentExists = await _context.Students.AnyAsync(s => s.Id == model.StudentId.Value);
                    if (studentExists)
                    {
                        _context.StudentParents.Add(new StudentParent
                        {
                            StudentId = model.StudentId.Value,
                            ParentId = parent.Id,
                            Relationship = string.IsNullOrWhiteSpace(model.Relationship) ? "Parent" : model.Relationship.Trim(),
                            IsPrimaryGuardian = model.IsPrimaryGuardian
                        });
                        await _context.SaveChangesAsync();
                    }
                }

                await transaction.CommitAsync();
                TempData["SuccessMessage"] = $"Parent '{parent.FullName}' created successfully.";
                return RedirectToAction(nameof(Details), new { id = parent.Id });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                if (createdUser != null) await _userManager.DeleteAsync(createdUser);
                ModelState.AddModelError(string.Empty, "Unable to save parent record.");
                ViewBag.Students = await _context.Students.Include(s => s.AcademicClass).OrderBy(s => s.FirstName).ToListAsync();
                return View(model);
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var parent = await _context.Parents
                .Include(p => p.StudentParents)
                    .ThenInclude(sp => sp.Student)
                        .ThenInclude(s => s!.AcademicClass)
                .Include(p => p.StudentParents)
                    .ThenInclude(sp => sp.Student)
                        .ThenInclude(s => s!.Section)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (parent == null) return NotFound();

            ViewBag.ParentEntity = parent;
            ViewBag.AllStudents = await _context.Students
                .Include(s => s.AcademicClass)
                .OrderBy(s => s.FirstName)
                .ToListAsync();

            return View(new ParentViewModel
            {
                Id = parent.Id,
                FullName = parent.FullName,
                Mobile = parent.Mobile,
                Email = parent.Email,
                Occupation = parent.Occupation,
                UserId = parent.UserId
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDetails(ParentViewModel model)
        {
            var parent = await _context.Parents.FindAsync(model.Id);
            if (parent == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please provide valid name and 10-digit mobile number.";
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }

            parent.FullName = model.FullName.Trim();
            parent.Mobile = model.Mobile.Trim();
            parent.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
            parent.Occupation = string.IsNullOrWhiteSpace(model.Occupation) ? null : model.Occupation.Trim();
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Parent details updated.";
            return RedirectToAction(nameof(Details), new { id = parent.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkStudent(int parentId, int studentId, string relationship, bool isPrimaryGuardian)
        {
            var parentExists = await _context.Parents.AnyAsync(p => p.Id == parentId);
            var studentExists = await _context.Students.AnyAsync(s => s.Id == studentId);
            if (!parentExists || !studentExists)
            {
                TempData["ErrorMessage"] = "Selected parent or student record was not found.";
                return RedirectToAction(nameof(Index));
            }

            var exists = await _context.StudentParents
                .AnyAsync(sp => sp.ParentId == parentId && sp.StudentId == studentId);

            if (exists)
            {
                TempData["ErrorMessage"] = "Student is already linked to this parent.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            _context.StudentParents.Add(new StudentParent
            {
                ParentId = parentId,
                StudentId = studentId,
                Relationship = string.IsNullOrWhiteSpace(relationship) ? "Parent" : relationship.Trim(),
                IsPrimaryGuardian = isPrimaryGuardian
            });
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Student linked to parent successfully.";
            return RedirectToAction(nameof(Details), new { id = parentId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnlinkStudent(int parentId, int studentId)
        {
            var link = await _context.StudentParents
                .FirstOrDefaultAsync(sp => sp.ParentId == parentId && sp.StudentId == studentId);
            if (link != null)
            {
                _context.StudentParents.Remove(link);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Student unlinked.";
            }

            return RedirectToAction(nameof(Details), new { id = parentId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkUserAccount(int parentId, string userEmail)
        {
            var parent = await _context.Parents.FindAsync(parentId);
            if (parent == null) return NotFound();

            if (!string.IsNullOrWhiteSpace(parent.UserId))
            {
                TempData["ErrorMessage"] = "This parent profile is already linked to an account.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            if (string.IsNullOrWhiteSpace(userEmail))
            {
                TempData["ErrorMessage"] = "Please enter the registered user email address to link.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            var targetUser = await _userManager.FindByEmailAsync(userEmail.Trim());
            if (targetUser == null || !targetUser.IsActive)
            {
                TempData["ErrorMessage"] = "No active Identity user was found with that email address.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            if (await _context.Parents.AnyAsync(p => p.UserId == targetUser.Id && p.Id != parentId))
            {
                TempData["ErrorMessage"] = "That user account is already linked to a different parent profile.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            if (!await _userManager.IsInRoleAsync(targetUser, "Parent"))
            {
                if (!await _roleManager.RoleExistsAsync("Parent"))
                {
                    await _roleManager.CreateAsync(new IdentityRole("Parent"));
                }
                var addRoleRes = await _userManager.AddToRoleAsync(targetUser, "Parent");
                if (!addRoleRes.Succeeded)
                {
                    TempData["ErrorMessage"] = "Unable to assign the Parent role to this user.";
                    return RedirectToAction(nameof(Details), new { id = parentId });
                }
            }

            if (!targetUser.EmailConfirmed)
            {
                targetUser.EmailConfirmed = true;
                await _userManager.UpdateAsync(targetUser);
            }

            parent.UserId = targetUser.Id;
            if (string.IsNullOrWhiteSpace(parent.Email))
            {
                parent.Email = targetUser.Email;
            }
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Securely linked parent profile to '{targetUser.Email}'.";
            return RedirectToAction(nameof(Details), new { id = parentId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateParentLogin(int parentId, string email, string temporaryPassword)
        {
            var parent = await _context.Parents.FindAsync(parentId);
            if (parent == null) return NotFound();

            if (!string.IsNullOrWhiteSpace(parent.UserId))
            {
                TempData["ErrorMessage"] = "This parent profile already has a linked login account.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            var trimmedEmail = (email ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmedEmail) || string.IsNullOrWhiteSpace(temporaryPassword))
            {
                TempData["ErrorMessage"] = "Email and temporary password are required to provision a parent login.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            if (await _userManager.FindByEmailAsync(trimmedEmail) != null)
            {
                TempData["ErrorMessage"] = "An account with this email already exists. Use 'Link Existing Account' instead.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            var user = new ApplicationUser
            {
                UserName = trimmedEmail,
                Email = trimmedEmail,
                FullName = parent.FullName,
                PhoneNumber = parent.Mobile,
                IsActive = true,
                EmailConfirmed = true,
                MustChangePassword = true,
                CreatedAt = DateTime.UtcNow
            };

            var createRes = await _userManager.CreateAsync(user, temporaryPassword);
            if (!createRes.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(" ", createRes.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            if (!await _roleManager.RoleExistsAsync("Parent"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Parent"));
            }

            var roleRes = await _userManager.AddToRoleAsync(user, "Parent");
            if (!roleRes.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                TempData["ErrorMessage"] = "Unable to assign Parent role.";
                return RedirectToAction(nameof(Details), new { id = parentId });
            }

            parent.UserId = user.Id;
            parent.Email = trimmedEmail;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Provisioned login account for '{trimmedEmail}'. Temporary password change is required on first sign-in.";
            return RedirectToAction(nameof(Details), new { id = parentId });
        }

        [Authorize(Roles = "Parent")]
        [HttpGet]
        public async Task<IActionResult> MyChildren()
        {
            var parent = await _portalResolver.ResolveParentAsync(User, includeChildren: true, activeParentOnly: true);

            if (parent == null)
            {
                ViewBag.ChildSubjects = new Dictionary<int, List<string>>();
                return View(Array.Empty<StudentParent>());
            }

            var linked = parent.StudentParents.Where(sp => sp.Student != null).ToList();
            var childSubjects = new Dictionary<int, List<string>>();
            foreach (var sp in linked)
            {
                var st = sp.Student!;
                var subs = await _academicService.GetApplicableSubjectsAsync(st.AcademicClassId, st.AcademicGroupId);
                childSubjects[st.Id] = subs.Select(s => s.Name).ToList();
            }

            ViewBag.ChildSubjects = childSubjects;
            return View(linked);
        }
    }
}

