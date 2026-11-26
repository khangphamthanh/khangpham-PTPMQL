using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace DemoMVC.Services;

public sealed record ActionPermission(string Controller, string Action, string Value);

public sealed class PermissionCatalog
{
    private readonly IReadOnlyList<ActionPermission> _permissions;

    public PermissionCatalog(IActionDescriptorCollectionProvider actions)
    {
        _permissions = actions.ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Where(descriptor => !descriptor.EndpointMetadata
                .OfType<Microsoft.AspNetCore.Authorization.IAllowAnonymous>().Any())
            .Select(descriptor => new ActionPermission(
                descriptor.ControllerName,
                descriptor.ActionName,
                $"{descriptor.ControllerName}.{descriptor.ActionName}"))
            .DistinctBy(permission => permission.Value)
            .OrderBy(permission => permission.Controller)
            .ThenBy(permission => permission.Action)
            .ToArray();
    }

    public IReadOnlyList<ActionPermission> All => _permissions;
}
