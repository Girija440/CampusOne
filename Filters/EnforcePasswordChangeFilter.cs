using CampusOne.Data;
using CampusOne.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Filters
{
    /// <summary>
    /// Enforces global account security invariants for authenticated requests:
    /// immediately blocks deactivated accounts and enforces MustChangePassword before accessing portal routes.
    /// </summary>
    public sealed class EnforcePasswordChangeFilter : IAsyncActionFilter
    {
        private static readonly HashSet<(string Controller, string Action)> AllowedWhenForced = new()
        {
            ("Account", "ChangePassword"),
            ("Account", "Logout"),
            ("Account", "AccessDenied"),
            ("Account", "ExternalLoginFailure"),
            ("Home", "Error")
        };

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public EnforcePasswordChangeFilter(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var httpUser = context.HttpContext.User;
            if (httpUser.Identity?.IsAuthenticated != true)
            {
                await next();
                return;
            }

            var controller = context.RouteData.Values["controller"]?.ToString() ?? string.Empty;
            var action = context.RouteData.Values["action"]?.ToString() ?? string.Empty;

            if (string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(action, "Logout", StringComparison.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            var userId = _userManager.GetUserId(httpUser);
            if (string.IsNullOrEmpty(userId))
            {
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                context.Result = CreateAuthRedirectOrUnauthorized(context);
                return;
            }

            var status = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.MustChangePassword })
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            if (status == null || !status.IsActive)
            {
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                await context.HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                context.Result = CreateAuthRedirectOrUnauthorized(context);
                return;
            }

            if (status.MustChangePassword &&
                !AllowedWhenForced.Any(a =>
                    string.Equals(a.Controller, controller, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(a.Action, action, StringComparison.OrdinalIgnoreCase)))
            {
                if (IsAjaxOrJsonRequest(context.HttpContext.Request))
                {
                    context.Result = new JsonResult(new
                    {
                        error = "You must update your temporary password before continuing.",
                        redirectUrl = "/Account/ChangePassword"
                    })
                    {
                        StatusCode = StatusCodes.Status403Forbidden
                    };
                    return;
                }

                context.Result = new RedirectToActionResult("ChangePassword", "Account", null);
                return;
            }

            await next();
        }

        private static bool IsAjaxOrJsonRequest(HttpRequest request)
        {
            if (string.Equals(request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var accept = request.Headers.Accept.ToString();
            return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase) &&
                   !accept.Contains("text/html", StringComparison.OrdinalIgnoreCase);
        }

        private static IActionResult CreateAuthRedirectOrUnauthorized(ActionExecutingContext context)
        {
            if (IsAjaxOrJsonRequest(context.HttpContext.Request))
            {
                return new JsonResult(new
                {
                    error = "Your session is no longer active. Please sign in again.",
                    redirectUrl = "/Account/Login"
                })
                {
                    StatusCode = StatusCodes.Status401Unauthorized
                };
            }

            return new RedirectToActionResult("Login", "Account", null);
        }
    }
}

