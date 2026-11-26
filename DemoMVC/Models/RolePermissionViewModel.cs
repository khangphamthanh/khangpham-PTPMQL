namespace DemoMVC.Models;

public sealed class RolePermissionViewModel
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public List<PermissionSelection> Permissions { get; set; } = [];
}

public sealed class PermissionSelection
{
    public string Controller { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool Selected { get; set; }
}
