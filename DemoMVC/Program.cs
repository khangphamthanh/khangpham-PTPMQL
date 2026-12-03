using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.")));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedEmail = true;
    options.SignIn.RequireConfirmedAccount = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddDefaultUI();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Home/AccessDenied";
});
builder.Services.Configure<SmtpEmailOptions>(builder.Configuration.GetSection("Smtp"));
var smtpOptions = builder.Configuration.GetSection("Smtp").Get<SmtpEmailOptions>();
if (smtpOptions is { IsConfigured: true })
{
    builder.Services.AddTransient<Microsoft.AspNetCore.Identity.UI.Services.IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddTransient<Microsoft.AspNetCore.Identity.UI.Services.IEmailSender, LoggingEmailSender>();
}
builder.Services.AddScoped<DynamicPermissionFilter>();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddSingleton<PermissionCatalog>();
builder.Services.AddMemoryCache();

// Add services to the container.
builder.Services.AddControllersWithViews(options => options.Filters.AddService<DynamicPermissionFilter>());
builder.Services.AddRazorPages();

var app = builder.Build();

await DbInitializer.InitializeAsync(app.Services, app.Configuration);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapRazorPages();
// http://localhost:5187/ControllerName/ActionName
// http://localhost:5187/Home/Index
// http://localhost:5187/Home
// http://localhost:5187

app.Run();
