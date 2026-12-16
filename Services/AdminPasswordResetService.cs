using System.Security.Cryptography;
using System.Text;
using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CampusOne.Services
{
    /// <summary>
    /// Handles persistent admin-assisted password reset requests, admin notifications,
    /// salted single-use cryptographic codes, and security audit logging.
    /// </summary>
    public class AdminPasswordResetService : IAdminPasswordResetService
    {
        public const int CodeExpiryMinutes = 15;
        public const int MaxVerificationAttempts = 5;

        private const int MaxGenerationsPerUserWindow = 5;
        private const int MaxGenerationsPerAdminWindow = 20;
        private const int MaxForgotRequestsPerIpWindow = 15;
        private const int MaxVerifyAttemptsPerIpWindow = 15;
        private const int MaxVerifyAttemptsPerIdentifierWindow = 8;

        private const string GenericVerificationError =
            "The reset code is invalid, has expired, or has exceeded the maximum verification attempts.";

        // 32 unambiguous uppercase characters (excludes 0/O and 1/I/L)
        private const string CodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        private const int CodeLength = 8;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly INotificationService _notificationService;
        private readonly IMemoryCache _cache;
        private readonly ILogger<AdminPasswordResetService> _logger;
        private readonly TimeProvider _timeProvider;

        public AdminPasswordResetService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            INotificationService notificationService,
            IMemoryCache cache,
            ILogger<AdminPasswordResetService> logger,
            TimeProvider? timeProvider = null)
        {
            _context = context;
            _userManager = userManager;
            _notificationService = notificationService;
            _cache = cache;
            _logger = logger;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public async Task<ApplicationUser?> FindUserByEmailOrStudentIdAsync(
            string identifier,
            CancellationToken cancellationToken = default)
        {
            var trimmed = identifier?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return null;
            }

            var userByEmail = await _userManager.FindByEmailAsync(trimmed);
            if (userByEmail != null)
            {
                return userByEmail;
            }

            var normalizedStudentId = trimmed.ToUpperInvariant();
            var studentUserId = await _context.Students
                .AsNoTracking()
                .Where(s => s.UserId != null && s.AdmissionNumber.ToUpper() == normalizedStudentId)
                .Select(s => s.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(studentUserId))
            {
                return null;
            }

            return await _userManager.FindByIdAsync(studentUserId);
        }

        public async Task<IReadOnlyList<AdminResetUserSummary>> SearchUsersAsync(
            string? search,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            var users = await _userManager.Users
                .AsNoTracking()
                .OrderByDescending(u => u.CreatedAt)
                .ToListAsync(cancellationToken);

            var userIds = users.Select(u => u.Id).ToList();

            var userRoles = await (from ur in _context.UserRoles.AsNoTracking()
                                   join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                   where userIds.Contains(ur.UserId)
                                   select new { ur.UserId, RoleName = r.Name })
                .ToListAsync(cancellationToken);

            var roleLookup = userRoles
                .GroupBy(x => x.UserId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).FirstOrDefault() ?? "Parent");

            var studentLookup = await _context.Students
                .AsNoTracking()
                .Where(s => s.UserId != null)
                .GroupBy(s => s.UserId!)
                .Select(g => new { UserId = g.Key, AdmissionNumber = g.OrderBy(x => x.Id).Select(x => x.AdmissionNumber).FirstOrDefault() })
                .ToDictionaryAsync(x => x.UserId, x => x.AdmissionNumber, cancellationToken);

            var teacherLookup = await _context.Teachers
                .AsNoTracking()
                .Where(t => t.UserId != null)
                .GroupBy(t => t.UserId!)
                .Select(g => new
                {
                    UserId = g.Key,
                    EmployeeNumber = g.OrderBy(x => x.Id).Select(x => x.EmployeeNumber).FirstOrDefault(),
                    Mobile = g.OrderBy(x => x.Id).Select(x => x.Mobile).FirstOrDefault()
                })
                .ToDictionaryAsync(x => x.UserId, cancellationToken);

            var parentMobileLookup = await _context.Parents
                .AsNoTracking()
                .Where(p => p.UserId != null)
                .GroupBy(p => p.UserId!)
                .Select(g => new { UserId = g.Key, Mobile = g.OrderBy(x => x.Id).Select(x => x.Mobile).FirstOrDefault() })
                .ToDictionaryAsync(x => x.UserId, x => x.Mobile, cancellationToken);

            var activeCodeCounts = await _context.PasswordResetCodes
                .AsNoTracking()
                .Where(c => !c.IsUsed && !c.IsRevoked && c.ExpiresAtUtc > nowUtc)
                .GroupBy(c => c.TargetUserId)
                .Select(g => new { TargetUserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TargetUserId, x => x.Count, cancellationToken);

            var summaries = users.Select(u =>
            {
                studentLookup.TryGetValue(u.Id, out var studentId);
                teacherLookup.TryGetValue(u.Id, out var teacherInfo);
                parentMobileLookup.TryGetValue(u.Id, out var parentMobile);
                activeCodeCounts.TryGetValue(u.Id, out var activeCount);

                var mobile = !string.IsNullOrWhiteSpace(u.PhoneNumber)
                    ? u.PhoneNumber
                    : !string.IsNullOrWhiteSpace(teacherInfo?.Mobile)
                        ? teacherInfo.Mobile
                        : parentMobile;

                return new AdminResetUserSummary
                {
                    UserId = u.Id,
                    FullName = u.FullName,
                    Email = u.Email ?? string.Empty,
                    Mobile = mobile,
                    Role = roleLookup.TryGetValue(u.Id, out var role) ? role : "Parent",
                    StudentId = studentId,
                    EmployeeNumber = teacherInfo?.EmployeeNumber,
                    IsActive = u.IsActive,
                    MustChangePassword = u.MustChangePassword,
                    CreatedAt = u.CreatedAt,
                    ActiveResetCodeCount = activeCount
                };
            });

            var q = search?.Trim();
            if (!string.IsNullOrWhiteSpace(q))
            {
                summaries = summaries.Where(s =>
                    s.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.Email.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.Role.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(s.Mobile) && s.Mobile.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(s.StudentId) && s.StudentId.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(s.EmployeeNumber) && s.EmployeeNumber.Contains(q, StringComparison.OrdinalIgnoreCase)));
            }

            return summaries.ToList();
        }

        public async Task<AdminResetUserSummary?> GetUserSummaryAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            var all = await SearchUsersAsync(null, cancellationToken);
            return all.FirstOrDefault(u => string.Equals(u.UserId, userId, StringComparison.Ordinal));
        }

        public async Task<IReadOnlyList<AdminResetRequestSummary>> GetResetRequestsAsync(
            string? statusFilter = null,
            string? search = null,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            var requests = await _context.PasswordResetRequests
                .AsNoTracking()
                .Include(r => r.TargetUser)
                .Include(r => r.ReviewedByAdmin)
                .Include(r => r.ResetCodes)
                .OrderByDescending(r => r.RequestedAtUtc)
                .Take(100)
                .ToListAsync(cancellationToken);

            var userIds = requests
                .Where(r => r.TargetUserId != null)
                .Select(r => r.TargetUserId!)
                .Distinct()
                .ToList();

            var roleLookup = await (from ur in _context.UserRoles.AsNoTracking()
                                    join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                    where userIds.Contains(ur.UserId)
                                    select new { ur.UserId, RoleName = r.Name })
                .GroupBy(x => x.UserId)
                .ToDictionaryAsync(g => g.Key, g => g.Select(x => x.RoleName).FirstOrDefault() ?? "Parent", cancellationToken);

            var studentLookup = await _context.Students
                .AsNoTracking()
                .Where(s => s.UserId != null && userIds.Contains(s.UserId))
                .GroupBy(s => s.UserId!)
                .Select(g => new { UserId = g.Key, AdmissionNumber = g.OrderBy(x => x.Id).Select(x => x.AdmissionNumber).FirstOrDefault() })
                .ToDictionaryAsync(x => x.UserId, x => x.AdmissionNumber, cancellationToken);

            var list = requests.Select(r =>
            {
                var uid = r.TargetUserId;
                var studentId = uid != null && studentLookup.TryGetValue(uid, out var stId) ? stId : null;
                var role = uid != null && roleLookup.TryGetValue(uid, out var rn) ? rn : "-";
                var activeCode = r.ResetCodes
                    .Where(c => !c.IsUsed && !c.IsRevoked && c.ExpiresAtUtc > nowUtc)
                    .OrderByDescending(c => c.CreatedAtUtc)
                    .FirstOrDefault();

                return new AdminResetRequestSummary
                {
                    Id = r.Id,
                    TargetUserId = uid,
                    FullName = r.TargetUser?.FullName ?? "Unknown / Unmatched",
                    Email = r.TargetUser?.Email ?? "-",
                    Role = role,
                    StudentId = studentId,
                    SubmittedIdentifier = r.SubmittedIdentifier,
                    Status = r.Status,
                    ReviewedByEmail = r.ReviewedByAdmin?.Email,
                    RequestedAtUtc = r.RequestedAtUtc,
                    ReviewedAtUtc = r.ReviewedAtUtc,
                    CompletedAtUtc = r.CompletedAtUtc,
                    ReviewNotes = r.ReviewNotes,
                    HasActiveCode = activeCode != null,
                    ActiveCodeExpiresAtUtc = activeCode?.ExpiresAtUtc
                };
            });

            if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                var sf = statusFilter.Trim();
                list = list.Where(r => string.Equals(r.Status, sf, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                list = list.Where(r =>
                    r.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    r.Email.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    r.SubmittedIdentifier.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(r.StudentId) && r.StudentId.Contains(q, StringComparison.OrdinalIgnoreCase)));
            }

            return list.ToList();
        }

        public async Task<AdminResetRequestDetail?> GetResetRequestDetailsAsync(
            int requestId,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            var req = await _context.PasswordResetRequests
                .AsNoTracking()
                .Include(r => r.ReviewedByAdmin)
                .Include(r => r.ResetCodes)
                .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

            if (req == null)
            {
                return null;
            }

            AdminResetUserSummary? targetSummary = null;
            List<AdminResetAuditEntry> relatedAudits = new();
            if (!string.IsNullOrWhiteSpace(req.TargetUserId))
            {
                targetSummary = await GetUserSummaryAsync(req.TargetUserId, cancellationToken);
                relatedAudits = await _context.PasswordResetAuditLogs
                    .AsNoTracking()
                    .Include(a => a.TargetUser)
                    .Include(a => a.AdminUser)
                    .Where(a => a.TargetUserId == req.TargetUserId)
                    .OrderByDescending(a => a.OccurredAtUtc)
                    .Take(10)
                    .Select(a => new AdminResetAuditEntry
                    {
                        Id = a.Id,
                        TargetUserId = a.TargetUserId,
                        TargetEmail = a.TargetUser != null ? a.TargetUser.Email : null,
                        AdminUserId = a.AdminUserId,
                        AdminEmail = a.AdminUser != null ? a.AdminUser.Email : null,
                        Action = a.Action,
                        Status = a.Status,
                        Notes = a.Notes,
                        OccurredAtUtc = a.OccurredAtUtc
                    })
                    .ToListAsync(cancellationToken);
            }

            var latestCode = req.ResetCodes
                .OrderByDescending(c => c.CreatedAtUtc)
                .FirstOrDefault();

            return new AdminResetRequestDetail
            {
                Id = req.Id,
                Status = req.Status,
                SubmittedIdentifier = req.SubmittedIdentifier,
                RequestedAtUtc = req.RequestedAtUtc,
                ReviewedByAdminId = req.ReviewedByAdminId,
                ReviewedByEmail = req.ReviewedByAdmin?.Email,
                ReviewedAtUtc = req.ReviewedAtUtc,
                ReviewNotes = req.ReviewNotes,
                CompletedAtUtc = req.CompletedAtUtc,
                TargetUser = targetSummary,
                LatestCodeCreatedAtUtc = latestCode?.CreatedAtUtc,
                LatestCodeExpiresAtUtc = latestCode?.ExpiresAtUtc,
                LatestCodeFailedAttempts = latestCode?.FailedAttempts ?? 0,
                LatestCodeIsActive = latestCode != null && !latestCode.IsUsed && !latestCode.IsRevoked && latestCode.ExpiresAtUtc > nowUtc,
                RelatedAuditLogs = relatedAudits
            };
        }

        public async Task<int> GetPendingRequestCountAsync(CancellationToken cancellationToken = default)
        {
            return await _context.PasswordResetRequests
                .AsNoTracking()
                .CountAsync(r => r.Status == "Pending", cancellationToken);
        }

        public async Task<IReadOnlyList<AdminResetAuditEntry>> GetRecentAuditLogsAsync(
            int count = 25,
            CancellationToken cancellationToken = default)
        {
            var limit = Math.Clamp(count, 1, 100);

            return await _context.PasswordResetAuditLogs
                .AsNoTracking()
                .Include(a => a.TargetUser)
                .Include(a => a.AdminUser)
                .OrderByDescending(a => a.OccurredAtUtc)
                .Take(limit)
                .Select(a => new AdminResetAuditEntry
                {
                    Id = a.Id,
                    TargetUserId = a.TargetUserId,
                    TargetEmail = a.TargetUser != null ? a.TargetUser.Email : null,
                    AdminUserId = a.AdminUserId,
                    AdminEmail = a.AdminUser != null ? a.AdminUser.Email : null,
                    Action = a.Action,
                    Status = a.Status,
                    Notes = a.Notes,
                    OccurredAtUtc = a.OccurredAtUtc
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<bool> SubmitResetRequestAsync(
            string identifier,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var trimmedIdentifier = (identifier ?? string.Empty).Trim();
            if (trimmedIdentifier.Length > 150) trimmedIdentifier = trimmedIdentifier[..150];

            var normalizedIp = NormalizeIp(ipAddress);
            var ipKey = $"fp-req-ip:{normalizedIp}";
            var withinRateLimit = TryConsumeRateLimit(ipKey, MaxForgotRequestsPerIpWindow, TimeSpan.FromMinutes(15));

            if (!withinRateLimit)
            {
                if (TryConsumeRateLimit($"fp-req-audit:{normalizedIp}", 1, TimeSpan.FromMinutes(15)))
                {
                    await WriteAuditAsync(
                        null,
                        null,
                        null,
                        "ResetRequested",
                        "RateLimited",
                        "Password reset requests throttled by IP rate limit",
                        ipAddress,
                        nowUtc,
                        cancellationToken);
                }

                return true;
            }

            var user = await FindUserByEmailOrStudentIdAsync(trimmedIdentifier, cancellationToken);
            if (user == null || !user.IsActive)
            {
                // Do not expose account existence or spam Admin notifications for unmatched accounts.
                await WriteAuditAsync(
                    null,
                    null,
                    null,
                    "ResetRequested",
                    "Unmatched",
                    "Reset request submitted for unknown or inactive identifier",
                    ipAddress,
                    nowUtc,
                    cancellationToken);
                return true;
            }

            // Prevent duplicate active requests for the same account
            var existingActiveRequest = await _context.PasswordResetRequests
                .Include(r => r.ResetCodes)
                .Where(r => r.TargetUserId == user.Id &&
                            (r.Status == "Pending" || r.Status == "Approved" || r.Status == "CodeGenerated"))
                .OrderByDescending(r => r.RequestedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            var hasUnexpiredCode = existingActiveRequest?.Status == "CodeGenerated" &&
                                   existingActiveRequest.ResetCodes.Any(c => !c.IsUsed && !c.IsRevoked && c.ExpiresAtUtc > nowUtc);

            if (existingActiveRequest != null &&
                (existingActiveRequest.Status == "Pending" || existingActiveRequest.Status == "Approved" || hasUnexpiredCode))
            {
                await WriteAuditAsync(
                    user.Id,
                    null,
                    null,
                    "DuplicateRequestSuppressed",
                    "Ignored",
                    $"Active password reset request #{existingActiveRequest.Id} ({existingActiveRequest.Status}) already exists",
                    ipAddress,
                    nowUtc,
                    cancellationToken);
                return true;
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var newRequest = new PasswordResetRequest
            {
                TargetUserId = user.Id,
                SubmittedIdentifier = trimmedIdentifier,
                Status = "Pending",
                RequestedAtUtc = nowUtc,
                RequestIpAddress = TruncateIp(ipAddress)
            };

            _context.PasswordResetRequests.Add(newRequest);
            await _context.SaveChangesAsync(cancellationToken);

            _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
            {
                TargetUserId = user.Id,
                AdminUserId = null,
                ResetCodeId = null,
                Action = "ResetRequested",
                Status = "Pending",
                Notes = $"Password reset request #{newRequest.Id} created awaiting admin review",
                IpAddress = TruncateIp(ipAddress),
                OccurredAtUtc = nowUtc
            });

            await _context.SaveChangesAsync(cancellationToken);

            // Notify all active Administrators immediately in the persistent Notifications table
            var activeAdminIds = await (from ur in _context.UserRoles.AsNoTracking()
                                        join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                        join u in _context.Users.AsNoTracking() on ur.UserId equals u.Id
                                        where r.Name == "Admin" && u.IsActive
                                        select u.Id)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (activeAdminIds.Count > 0)
            {
                var studentId = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.UserId == user.Id)
                    .Select(s => s.AdmissionNumber)
                    .FirstOrDefaultAsync(cancellationToken);

                var idDetail = !string.IsNullOrWhiteSpace(studentId)
                    ? $"{user.Email} / Student ID: {studentId}"
                    : (user.Email ?? trimmedIdentifier);

                await _notificationService.SendBulkNotificationsAsync(
                    activeAdminIds,
                    $"Password Reset Request #{newRequest.Id}",
                    $"{user.FullName} ({idDetail}) requested a password reset on {nowUtc:dd MMM yyyy, HH:mm} UTC. Status: Pending.",
                    "PasswordReset",
                    $"/UserManagement/ReviewResetRequest/{newRequest.Id}",
                    user.Id);
            }

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Password reset request #{RequestId} saved and {AdminCount} administrator(s) notified for user {TargetUserId}.",
                newRequest.Id,
                activeAdminIds.Count,
                user.Id);

            return true;
        }

        public async Task<AdminResetActionResult> ApproveResetRequestAsync(
            int requestId,
            string adminUserId,
            string? reviewNotes,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var request = await _context.PasswordResetRequests
                .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

            if (request == null || string.IsNullOrWhiteSpace(request.TargetUserId))
            {
                return new AdminResetActionResult { Succeeded = false, Message = "Password reset request was not found." };
            }

            if (request.Status == "Completed" || request.Status == "Rejected")
            {
                return new AdminResetActionResult { Succeeded = false, Message = $"Cannot approve a request that is already {request.Status}." };
            }

            if (request.Status == "Approved" || request.Status == "CodeGenerated")
            {
                return new AdminResetActionResult { Succeeded = true, Message = "Request is already approved." };
            }

            var targetUser = await _userManager.FindByIdAsync(request.TargetUserId);
            if (targetUser == null || !targetUser.IsActive)
            {
                return new AdminResetActionResult { Succeeded = false, Message = "Target account is missing or inactive." };
            }

            request.Status = "Approved";
            request.ReviewedByAdminId = adminUserId;
            request.ReviewedAtUtc = nowUtc;
            request.ReviewNotes = TruncateNotes(reviewNotes);

            _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
            {
                TargetUserId = request.TargetUserId,
                AdminUserId = adminUserId,
                ResetCodeId = null,
                Action = "RequestApproved",
                Status = "Success",
                Notes = $"Admin verified identity and approved reset request #{request.Id}",
                IpAddress = TruncateIp(ipAddress),
                OccurredAtUtc = nowUtc
            });

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Admin {AdminUserId} approved password reset request #{RequestId}.", adminUserId, request.Id);

            return new AdminResetActionResult
            {
                Succeeded = true,
                Message = "Request approved. You may now generate the one-time reset code."
            };
        }

        public async Task<AdminResetActionResult> RejectResetRequestAsync(
            int requestId,
            string adminUserId,
            string? reviewNotes,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var request = await _context.PasswordResetRequests
                .Include(r => r.ResetCodes)
                .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

            if (request == null)
            {
                return new AdminResetActionResult { Succeeded = false, Message = "Password reset request was not found." };
            }

            if (request.Status == "Completed")
            {
                return new AdminResetActionResult { Succeeded = false, Message = "Cannot reject a request that has already been completed." };
            }

            if (request.Status == "Rejected")
            {
                return new AdminResetActionResult { Succeeded = true, Message = "Request is already rejected." };
            }

            foreach (var code in request.ResetCodes.Where(c => !c.IsUsed && !c.IsRevoked))
            {
                code.IsRevoked = true;
                code.RevokedAtUtc = nowUtc;
            }

            request.Status = "Rejected";
            request.ReviewedByAdminId = adminUserId;
            request.ReviewedAtUtc = nowUtc;
            request.ReviewNotes = TruncateNotes(reviewNotes);

            _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
            {
                TargetUserId = request.TargetUserId,
                AdminUserId = adminUserId,
                ResetCodeId = null,
                Action = "RequestRejected",
                Status = "Rejected",
                Notes = $"Admin rejected password reset request #{request.Id}",
                IpAddress = TruncateIp(ipAddress),
                OccurredAtUtc = nowUtc
            });

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Admin {AdminUserId} rejected password reset request #{RequestId}.", adminUserId, request.Id);

            return new AdminResetActionResult
            {
                Succeeded = true,
                Message = "Password reset request rejected. No reset code was generated."
            };
        }

        public async Task<AdminResetCodeGenerationResult> GenerateCodeForRequestAsync(
            int requestId,
            string adminUserId,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var request = await _context.PasswordResetRequests
                .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

            if (request == null || string.IsNullOrWhiteSpace(request.TargetUserId))
            {
                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = "Password reset request was not found."
                };
            }

            if (request.Status != "Approved" && request.Status != "CodeGenerated")
            {
                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = request.Status == "Pending"
                        ? "This request must be approved after identity verification before a reset code can be generated."
                        : $"Cannot generate a reset code for a request with status '{request.Status}'."
                };
            }

            return await IssueCodeInternalAsync(request.TargetUserId, adminUserId, request, ipAddress, cancellationToken);
        }

        public async Task<AdminResetCodeGenerationResult> GenerateResetCodeAsync(
            string targetUserId,
            string adminUserId,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(targetUserId) || string.IsNullOrWhiteSpace(adminUserId))
            {
                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = "Target account or administrator identity is missing."
                };
            }

            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            // Reuse any open Pending/Approved request for this target user (promoting Pending -> Approved after explicit admin confirmation),
            // or create a directly-approved PasswordResetRequest record so the entire audit & state machine remains unified.
            var existingRequest = await _context.PasswordResetRequests
                .Where(r => r.TargetUserId == targetUserId && (r.Status == "Pending" || r.Status == "Approved" || r.Status == "CodeGenerated"))
                .OrderByDescending(r => r.RequestedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            if (existingRequest == null)
            {
                var targetUser = await _userManager.FindByIdAsync(targetUserId);
                if (targetUser == null)
                {
                    return new AdminResetCodeGenerationResult { Succeeded = false, ErrorMessage = "Target user account was not found." };
                }

                existingRequest = new PasswordResetRequest
                {
                    TargetUserId = targetUser.Id,
                    SubmittedIdentifier = targetUser.Email ?? targetUser.UserName ?? targetUser.Id,
                    Status = "Approved",
                    ReviewedByAdminId = adminUserId,
                    RequestedAtUtc = nowUtc,
                    ReviewedAtUtc = nowUtc,
                    ReviewNotes = "Admin-initiated verified reset",
                    RequestIpAddress = TruncateIp(ipAddress)
                };
                _context.PasswordResetRequests.Add(existingRequest);
                await _context.SaveChangesAsync(cancellationToken);
            }
            else if (existingRequest.Status == "Pending")
            {
                existingRequest.Status = "Approved";
                existingRequest.ReviewedByAdminId = adminUserId;
                existingRequest.ReviewedAtUtc = nowUtc;
                existingRequest.ReviewNotes = "Approved during direct admin reset issuance";
                await _context.SaveChangesAsync(cancellationToken);
            }

            return await IssueCodeInternalAsync(targetUserId, adminUserId, existingRequest, ipAddress, cancellationToken);
        }

        private async Task<AdminResetCodeGenerationResult> IssueCodeInternalAsync(
            string targetUserId,
            string adminUserId,
            PasswordResetRequest request,
            string? ipAddress,
            CancellationToken cancellationToken)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            var targetUser = await _userManager.FindByIdAsync(targetUserId);
            if (targetUser == null)
            {
                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = "Target user account was not found."
                };
            }

            if (!targetUser.IsActive)
            {
                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = "Cannot issue a reset code for a deactivated account."
                };
            }

            var adminThrottleKey = $"fp-gen-admin:{adminUserId}:{NormalizeIp(ipAddress)}";
            if (!TryConsumeRateLimit(adminThrottleKey, MaxGenerationsPerAdminWindow, TimeSpan.FromMinutes(15)))
            {
                await WriteAuditAsync(
                    targetUser.Id,
                    adminUserId,
                    null,
                    "CodeGenerationBlocked",
                    "RateLimited",
                    "Administrator code generation rate limit exceeded",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = "Too many reset codes generated recently. Please wait a few minutes before trying again."
                };
            }

            var windowStart = nowUtc.AddMinutes(-15);
            var recentTargetCount = await _context.PasswordResetCodes
                .AsNoTracking()
                .CountAsync(c => c.TargetUserId == targetUser.Id && c.CreatedAtUtc >= windowStart, cancellationToken);

            if (recentTargetCount >= MaxGenerationsPerUserWindow)
            {
                await WriteAuditAsync(
                    targetUser.Id,
                    adminUserId,
                    null,
                    "CodeGenerationBlocked",
                    "RateLimited",
                    "Target account code generation limit exceeded",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return new AdminResetCodeGenerationResult
                {
                    Succeeded = false,
                    ErrorMessage = "Maximum reset code generation limit reached for this account. Please wait 15 minutes."
                };
            }

            var plainCode = GenerateCryptographicCode();
            var normalizedCode = NormalizeCodeInput(plainCode);
            var salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            var hash = ComputeCodeHashHex(salt, normalizedCode);
            var expiresAtUtc = nowUtc.AddMinutes(CodeExpiryMinutes);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var activePrevious = await _context.PasswordResetCodes
                .Where(c => c.TargetUserId == targetUser.Id && !c.IsUsed && !c.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var oldCode in activePrevious)
            {
                oldCode.IsRevoked = true;
                oldCode.RevokedAtUtc = nowUtc;
            }

            if (activePrevious.Count > 0)
            {
                _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
                {
                    TargetUserId = targetUser.Id,
                    AdminUserId = adminUserId,
                    ResetCodeId = null,
                    Action = "PreviousCodesRevoked",
                    Status = "Revoked",
                    Notes = $"Revoked {activePrevious.Count} outstanding code(s) prior to issuing new code for request #{request.Id}",
                    IpAddress = TruncateIp(ipAddress),
                    OccurredAtUtc = nowUtc
                });
            }

            var newEntity = new PasswordResetCode
            {
                TargetUserId = targetUser.Id,
                IssuedByAdminId = adminUserId,
                RequestId = request.Id,
                CodeSalt = salt,
                CodeHash = hash,
                CreatedAtUtc = nowUtc,
                ExpiresAtUtc = expiresAtUtc,
                FailedAttempts = 0,
                IsUsed = false,
                IsRevoked = false
            };

            _context.PasswordResetCodes.Add(newEntity);
            await _context.SaveChangesAsync(cancellationToken);

            request.Status = "CodeGenerated";
            if (string.IsNullOrWhiteSpace(request.ReviewedByAdminId))
            {
                request.ReviewedByAdminId = adminUserId;
                request.ReviewedAtUtc = nowUtc;
            }

            _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
            {
                TargetUserId = targetUser.Id,
                AdminUserId = adminUserId,
                ResetCodeId = newEntity.Id,
                Action = "CodeGenerated",
                Status = "Success",
                Notes = $"15-minute single-use reset code issued for request #{request.Id} (ExpiresUtc={expiresAtUtc:yyyy-MM-dd HH:mm:ss}Z)",
                IpAddress = TruncateIp(ipAddress),
                OccurredAtUtc = nowUtc
            });

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Admin {AdminUserId} issued single-use password reset code #{ResetCodeId} for request #{RequestId} (user {TargetUserId}).",
                adminUserId,
                newEntity.Id,
                request.Id,
                targetUser.Id);

            return new AdminResetCodeGenerationResult
            {
                Succeeded = true,
                RequestId = request.Id,
                PlainTextCode = plainCode,
                ExpiresAtUtc = expiresAtUtc,
                RevokedPreviousCount = activePrevious.Count
            };
        }

        public async Task<AdminResetVerificationResult> ResetPasswordWithCodeAsync(
            string identifier,
            string resetCode,
            string newPassword,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var normalizedId = (identifier ?? string.Empty).Trim().ToUpperInvariant();
            var ipNorm = NormalizeIp(ipAddress);

            var ipOk = TryConsumeRateLimit($"fp-ver-ip:{ipNorm}", MaxVerifyAttemptsPerIpWindow, TimeSpan.FromMinutes(15));
            var idOk = TryConsumeRateLimit($"fp-ver-id:{ipNorm}:{normalizedId}", MaxVerifyAttemptsPerIdentifierWindow, TimeSpan.FromMinutes(15));

            if (!ipOk || !idOk)
            {
                if (TryConsumeRateLimit($"fp-ver-audit:{ipNorm}", 1, TimeSpan.FromMinutes(15)))
                {
                    await WriteAuditAsync(
                        null,
                        null,
                        null,
                        "VerificationBlocked",
                        "RateLimited",
                        "Password reset code verification rate limit exceeded",
                        ipAddress,
                        nowUtc,
                        cancellationToken);
                }

                return new AdminResetVerificationResult
                {
                    Succeeded = false,
                    IsRateLimited = true,
                    Errors = { "Too many verification attempts. Please wait 15 minutes before trying again." }
                };
            }

            var normalizedInputCode = NormalizeCodeInput(resetCode);
            var user = await FindUserByEmailOrStudentIdAsync(identifier ?? string.Empty, cancellationToken);

            if (user == null || !user.IsActive || string.IsNullOrEmpty(normalizedInputCode))
            {
                await WriteAuditAsync(
                    user?.Id,
                    null,
                    null,
                    "VerificationFailed",
                    "Rejected",
                    "Unknown/inactive account or empty reset code",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return FailGeneric();
            }

            var activeCode = await _context.PasswordResetCodes
                .Where(c => c.TargetUserId == user.Id && !c.IsUsed && !c.IsRevoked)
                .OrderByDescending(c => c.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            if (activeCode == null)
            {
                await WriteAuditAsync(
                    user.Id,
                    null,
                    null,
                    "VerificationFailed",
                    "Rejected",
                    "No active reset code found for account",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return FailGeneric();
            }

            if (nowUtc > activeCode.ExpiresAtUtc)
            {
                activeCode.IsRevoked = true;
                activeCode.RevokedAtUtc = nowUtc;
                await _context.SaveChangesAsync(cancellationToken);

                await WriteAuditAsync(
                    user.Id,
                    activeCode.IssuedByAdminId,
                    activeCode.Id,
                    "VerificationFailed",
                    "Rejected",
                    "Reset code expired",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return FailGeneric();
            }

            if (activeCode.FailedAttempts >= MaxVerificationAttempts)
            {
                activeCode.IsRevoked = true;
                activeCode.RevokedAtUtc = nowUtc;
                await _context.SaveChangesAsync(cancellationToken);

                await WriteAuditAsync(
                    user.Id,
                    activeCode.IssuedByAdminId,
                    activeCode.Id,
                    "MaxAttemptsLocked",
                    "Revoked",
                    "Reset code locked after reaching max failed attempts",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return FailGeneric();
            }

            if (!VerifyCodeHash(activeCode.CodeSalt, activeCode.CodeHash, normalizedInputCode))
            {
                activeCode.FailedAttempts += 1;
                var maxReached = activeCode.FailedAttempts >= MaxVerificationAttempts;
                if (maxReached)
                {
                    activeCode.IsRevoked = true;
                    activeCode.RevokedAtUtc = nowUtc;
                }

                await _context.SaveChangesAsync(cancellationToken);

                await WriteAuditAsync(
                    user.Id,
                    activeCode.IssuedByAdminId,
                    activeCode.Id,
                    maxReached ? "MaxAttemptsLocked" : "VerificationFailed",
                    maxReached ? "Revoked" : "Rejected",
                    maxReached
                        ? $"Revoked code after {MaxVerificationAttempts} invalid verification attempts"
                        : $"Invalid reset code attempt ({activeCode.FailedAttempts}/{MaxVerificationAttempts})",
                    ipAddress,
                    nowUtc,
                    cancellationToken);

                return FailGeneric();
            }

            var passwordErrors = new List<string>();
            foreach (var validator in _userManager.PasswordValidators)
            {
                var valResult = await validator.ValidateAsync(_userManager, user, newPassword);
                if (!valResult.Succeeded)
                {
                    passwordErrors.AddRange(valResult.Errors.Select(e => e.Description));
                }
            }

            if (passwordErrors.Count > 0)
            {
                return new AdminResetVerificationResult
                {
                    Succeeded = false,
                    Errors = passwordErrors.Distinct().ToList()
                };
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var identityToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, identityToken, newPassword);
            if (!resetResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new AdminResetVerificationResult
                {
                    Succeeded = false,
                    Errors = resetResult.Errors.Select(e => e.Description).ToList()
                };
            }

            if (user.MustChangePassword)
            {
                user.MustChangePassword = false;
                await _userManager.UpdateAsync(user);
            }

            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            activeCode.IsUsed = true;
            activeCode.UsedAtUtc = nowUtc;

            if (activeCode.RequestId.HasValue)
            {
                var linkedRequest = await _context.PasswordResetRequests
                    .FirstOrDefaultAsync(r => r.Id == activeCode.RequestId.Value, cancellationToken);
                if (linkedRequest != null && linkedRequest.Status != "Rejected")
                {
                    linkedRequest.Status = "Completed";
                    linkedRequest.CompletedAtUtc = nowUtc;
                }
            }

            _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
            {
                TargetUserId = user.Id,
                AdminUserId = activeCode.IssuedByAdminId,
                ResetCodeId = activeCode.Id,
                Action = "PasswordResetCompleted",
                Status = "Success",
                Notes = activeCode.RequestId.HasValue
                    ? $"User verified one-time reset code and completed request #{activeCode.RequestId.Value}"
                    : "User verified one-time reset code and updated password",
                IpAddress = TruncateIp(ipAddress),
                OccurredAtUtc = nowUtc
            });

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Admin-assisted password reset completed for user {TargetUserId} using code #{ResetCodeId}.", user.Id, activeCode.Id);

            return new AdminResetVerificationResult { Succeeded = true };
        }

        private bool TryConsumeRateLimit(string cacheKey, int maxRequests, TimeSpan window)
        {
            var now = _timeProvider.GetUtcNow();
            var entry = _cache.GetOrCreate(cacheKey, ce =>
            {
                ce.AbsoluteExpirationRelativeToNow = window;
                ce.Size = 1;
                return new RateWindowState { WindowStart = now, Count = 0 };
            })!;

            lock (entry)
            {
                if (now - entry.WindowStart >= window)
                {
                    entry.WindowStart = now;
                    entry.Count = 0;
                }

                if (entry.Count >= maxRequests)
                {
                    return false;
                }

                entry.Count++;
                return true;
            }
        }

        public async Task<AdminResetActionResult> SetTemporaryPasswordAsync(
            string targetUserId,
            string adminUserId,
            string temporaryPassword,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var user = await _userManager.FindByIdAsync(targetUserId);
            if (user == null)
            {
                return new AdminResetActionResult { Succeeded = false, Message = "User account was not found." };
            }

            if (!user.IsActive)
            {
                return new AdminResetActionResult { Succeeded = false, Message = "Cannot set a temporary password for an inactive account." };
            }

            if (string.IsNullOrWhiteSpace(temporaryPassword) || temporaryPassword.Length < 8)
            {
                return new AdminResetActionResult
                {
                    Succeeded = false,
                    Message = "Temporary password must be at least 8 characters long and meet password complexity rules."
                };
            }

            foreach (var validator in _userManager.PasswordValidators)
            {
                var valRes = await validator.ValidateAsync(_userManager, user, temporaryPassword);
                if (!valRes.Succeeded)
                {
                    return new AdminResetActionResult
                    {
                        Succeeded = false,
                        Message = string.Join(" ", valRes.Errors.Select(e => e.Description))
                    };
                }
            }

            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetRes = await _userManager.ResetPasswordAsync(user, token, temporaryPassword);
            if (!resetRes.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new AdminResetActionResult
                {
                    Succeeded = false,
                    Message = string.Join(" ", resetRes.Errors.Select(e => e.Description))
                };
            }

            user.MustChangePassword = true;
            var updateRes = await _userManager.UpdateAsync(user);
            if (!updateRes.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new AdminResetActionResult { Succeeded = false, Message = "Unable to update account password flag." };
            }

            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            await _userManager.UpdateSecurityStampAsync(user);

            // Revoke any outstanding active reset codes when admin sets a temporary password
            var activeCodes = await _context.PasswordResetCodes
                .Where(c => c.TargetUserId == user.Id && !c.IsUsed && !c.IsRevoked)
                .ToListAsync(cancellationToken);
            foreach (var c in activeCodes)
            {
                c.IsRevoked = true;
                c.RevokedAtUtc = nowUtc;
            }

            await WriteAuditAsync(
                user.Id,
                adminUserId,
                null,
                "TemporaryPasswordSet",
                "Success",
                "Administrator set a forced-change temporary password",
                ipAddress,
                nowUtc,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("Admin {AdminUserId} set temporary password for {TargetUserId}.", adminUserId, user.Id);

            return new AdminResetActionResult
            {
                Succeeded = true,
                Message = $"Temporary password set for '{user.Email}'. User must change it on next sign-in."
            };
        }

        public async Task RecordAdminSecurityEventAsync(
            string targetUserId,
            string adminUserId,
            string action,
            string status,
            string notes,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            await WriteAuditAsync(
                targetUserId,
                adminUserId,
                null,
                action,
                status,
                notes,
                ipAddress,
                _timeProvider.GetUtcNow().UtcDateTime,
                cancellationToken);
        }

        private async Task WriteAuditAsync(
            string? targetUserId,
            string? adminUserId,
            int? resetCodeId,
            string action,
            string status,
            string notes,
            string? ipAddress,
            DateTime occurredAtUtc,
            CancellationToken cancellationToken)
        {
            _context.PasswordResetAuditLogs.Add(new PasswordResetAuditLog
            {
                TargetUserId = targetUserId,
                AdminUserId = adminUserId,
                ResetCodeId = resetCodeId,
                Action = action,
                Status = status,
                Notes = notes,
                IpAddress = TruncateIp(ipAddress),
                OccurredAtUtc = occurredAtUtc
            });

            await _context.SaveChangesAsync(cancellationToken);
        }

        private static AdminResetVerificationResult FailGeneric() => new()
        {
            Succeeded = false,
            Errors = { GenericVerificationError }
        };

        private static string GenerateCryptographicCode()
        {
            Span<char> chars = stackalloc char[CodeLength];
            for (var i = 0; i < CodeLength; i++)
            {
                chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
            }

            return $"{new string(chars[..4])}-{new string(chars[4..])}";
        }

        private static string NormalizeCodeInput(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return string.Empty;
            }

            return new string(code.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        private static string ComputeCodeHashHex(string salt, string normalizedCode)
        {
            var payload = Encoding.UTF8.GetBytes($"{salt}:{normalizedCode}");
            return Convert.ToHexString(SHA256.HashData(payload));
        }

        private static bool VerifyCodeHash(string salt, string expectedHashHex, string normalizedInputCode)
        {
            try
            {
                var expectedBytes = Convert.FromHexString(expectedHashHex);
                var actualBytes = Convert.FromHexString(ComputeCodeHashHex(salt, normalizedInputCode));
                return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static string NormalizeIp(string? ip)
            => string.IsNullOrWhiteSpace(ip) ? "unknown" : ip.Trim();

        private static string? TruncateIp(string? ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return null;
            var trimmed = ip.Trim();
            return trimmed.Length <= 64 ? trimmed : trimmed[..64];
        }

        private static string? TruncateNotes(string? notes)
        {
            if (string.IsNullOrWhiteSpace(notes)) return null;
            var trimmed = notes.Trim();
            return trimmed.Length <= 300 ? trimmed : trimmed[..300];
        }

        private sealed class RateWindowState
        {
            public DateTimeOffset WindowStart { get; set; }
            public int Count { get; set; }
        }
    }
}
