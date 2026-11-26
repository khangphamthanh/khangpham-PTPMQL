namespace DemoMVC.Models;

public sealed class UserRoleViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> AvailableRoles { get; set; } = [];
    public List<string> SelectedRoles { get; set; } = [];
}
