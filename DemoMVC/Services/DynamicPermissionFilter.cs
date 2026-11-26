using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;

namespace DemoMVC.Services;

public sealed class DynamicPermissionFilter(
    UserManager<Models.ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var descriptor = context.ActionDescriptor as ControllerActionDescriptor;
        if (descriptor is null || context.Filters.OfType<IAllowAnonymousFilter>().Any() ||
            descriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            var returnUrl = context.HttpContext.Request.Path + context.HttpContext.Request.QueryString;
            context.Result = new RedirectToPageResult(
                "/Account/Login",
                new { area = "Identity", returnUrl });
            return;
        }

        if (user.IsInRole("Admin"))
        {
            return;
        }

        var appUser = await userManager.GetUserAsync(user);
        if (appUser is null)
        {
            context.Result = new ChallengeResult();
            return;
        }

        var permission = $"{descriptor.ControllerName}.{descriptor.ActionName}";
        var roles = await userManager.GetRolesAsync(appUser);
        foreach (var roleName in roles)
        {
            var role = await roleManager.FindByNameAsync(roleName);
            if (role is null)
            {
                continue;
            }

            var claims = await roleManager.GetClaimsAsync(role);
            if (claims.Any(claim =>
                    claim.Type == PermissionClaim.Type &&
                    string.Equals(claim.Value, permission, StringComparison.Ordinal)))
            {
                return;
            }
        }

        if (context.HttpContext.Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
            context.HttpContext.Request.Headers.Accept.Any(value =>
                value?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true))
        {
            context.Result = new JsonResult(new
            {
                success = false,
                message = "Bạn không có quyền thực hiện thao tác này."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
        else
        {
            context.Result = new RedirectToActionResult("AccessDenied", "Home", null);
        }
    }
}

public static class PermissionClaim
{
    public const string Type = "Permission";
}
