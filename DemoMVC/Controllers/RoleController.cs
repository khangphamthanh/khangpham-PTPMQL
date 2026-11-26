using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

public sealed class RoleController(
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    PermissionCatalog permissionCatalog) : Controller
{
    public async Task<IActionResult> Index(string searchString = "", int page = 1, int pageSize = 10)
    {
        searchString = searchString?.Trim() ?? string.Empty;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = roleManager.Roles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(searchString))
        {
            query = query.Where(role => role.Name!.Contains(searchString));
        }

        var totalRecords = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)pageSize));
        page = Math.Min(page, totalPages);
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalRecords = totalRecords;
        ViewBag.PageSize = pageSize;
        ViewBag.SearchString = searchString;
        return View(await query.OrderBy(role => role.Name)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name)
    {
        name = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["RoleError"] = "Role name is required.";
            return RedirectToAction(nameof(Index));
        }

        var result = await roleManager.CreateAsync(new IdentityRole(name));
        TempData[result.Succeeded ? "RoleMessage" : "RoleError"] = result.Succeeded
            ? "Role created."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, string name)
    {
        var role = await roleManager.FindByIdAsync(id);
        name = name?.Trim() ?? string.Empty;
        if (role is null || string.IsNullOrWhiteSpace(name))
        {
            TempData["RoleError"] = "Role or role name is invalid.";
            return RedirectToAction(nameof(Index));
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            TempData["RoleError"] = "The Admin role cannot be renamed.";
            return RedirectToAction(nameof(Index));
        }

        role.Name = name;
        var result = await roleManager.UpdateAsync(role);
        TempData[result.Succeeded ? "RoleMessage" : "RoleError"] = result.Succeeded
            ? "Role updated."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase) ||
            (await userManager.GetUsersInRoleAsync(role.Name!)).Count != 0)
        {
            TempData["RoleError"] = "The Admin role or a role assigned to users cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        var result = await roleManager.DeleteAsync(role);
        TempData[result.Succeeded ? "RoleMessage" : "RoleError"] = result.Succeeded
            ? "Role deleted."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> UserRoles(string searchString = "", int page = 1, int pageSize = 10)
    {
        searchString = searchString?.Trim() ?? string.Empty;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var usersQuery = userManager.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(searchString))
        {
            usersQuery = usersQuery.Where(user => user.Email!.Contains(searchString));
        }

        var totalRecords = await usersQuery.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)pageSize));
        page = Math.Min(page, totalPages);
        var users = await usersQuery.OrderBy(user => user.Email)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var availableRoles = await roleManager.Roles.Select(role => role.Name!).ToListAsync();
        var userRoles = new List<UserRoleViewModel>(users.Count);
        foreach (var user in users)
        {
            userRoles.Add(new UserRoleViewModel
            {
                UserId = user.Id,
                Email = user.Email ?? string.Empty,
                AvailableRoles = availableRoles,
                SelectedRoles = (await userManager.GetRolesAsync(user)).ToList()
            });
        }

        ViewBag.UserRoles = userRoles;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.SearchString = searchString;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveUserRoles(string userId, string[]? roles)
    {
        roles ??= [];
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        var availableRoles = await roleManager.Roles.Select(role => role.Name!).ToListAsync();
        if (roles.Except(availableRoles, StringComparer.OrdinalIgnoreCase).Any())
        {
            return BadRequest("One or more roles are invalid.");
        }

        var removesAdmin = !roles.Contains("Admin", StringComparer.OrdinalIgnoreCase) &&
                           await userManager.IsInRoleAsync(user, "Admin");
        if (removesAdmin && userId == userManager.GetUserId(User))
        {
            TempData["RoleError"] = "You cannot remove your own Admin role.";
            return RedirectToAction(nameof(UserRoles));
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        if (removesAdmin && (await userManager.GetUsersInRoleAsync("Admin")).Count <= 1)
        {
            TempData["RoleError"] = "The last Admin account cannot lose its Admin role.";
            return RedirectToAction(nameof(UserRoles));
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var removeResult = await userManager.RemoveFromRolesAsync(user, currentRoles.Except(roles));
        var addResult = await userManager.AddToRolesAsync(user, roles.Except(currentRoles));
        if (removeResult.Succeeded && addResult.Succeeded)
        {
            await transaction.CommitAsync();
        }
        else
        {
            await transaction.RollbackAsync();
        }

        var errors = removeResult.Errors.Concat(addResult.Errors).Select(error => error.Description);
        TempData[removeResult.Succeeded && addResult.Succeeded ? "RoleMessage" : "RoleError"] =
            removeResult.Succeeded && addResult.Succeeded
                ? "User roles updated. The user must sign in again for role changes to apply."
                : string.Join(" ", errors);
        return RedirectToAction(nameof(UserRoles));
    }

    public async Task<IActionResult> Permissions(string roleId)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null)
        {
            return NotFound();
        }

        var claims = await roleManager.GetClaimsAsync(role);
        var selected = claims.Where(claim => claim.Type == PermissionClaim.Type)
            .Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        var model = new RolePermissionViewModel
        {
            RoleId = role.Id,
            RoleName = role.Name ?? string.Empty,
            Permissions = permissionCatalog.All.Select(permission => new PermissionSelection
            {
                Controller = permission.Controller,
                Action = permission.Action,
                Value = permission.Value,
                Selected = selected.Contains(permission.Value)
            }).ToList()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Permissions(RolePermissionViewModel model)
    {
        var role = await roleManager.FindByIdAsync(model.RoleId);
        if (role is null)
        {
            return NotFound();
        }

        var allowed = permissionCatalog.All.Select(permission => permission.Value)
            .ToHashSet(StringComparer.Ordinal);
        var requested = model.Permissions.Where(permission => permission.Selected)
            .Select(permission => permission.Value).ToHashSet(StringComparer.Ordinal);
        if (requested.Except(allowed).Any())
        {
            return BadRequest("The permission list contains an unknown action.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var existing = await roleManager.GetClaimsAsync(role);
        foreach (var claim in existing.Where(claim => claim.Type == PermissionClaim.Type))
        {
            var result = await roleManager.RemoveClaimAsync(role, claim);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
            }
        }

        foreach (var permission in requested)
        {
            var result = await roleManager.AddClaimAsync(
                role,
                new System.Security.Claims.Claim(PermissionClaim.Type, permission));
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
            }
        }

        await transaction.CommitAsync();
        TempData["RoleMessage"] = "Role permissions updated.";
        return RedirectToAction(nameof(Index));
    }
}
