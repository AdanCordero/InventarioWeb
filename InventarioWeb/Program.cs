using InventarioWeb.Data;

var builder = WebApplication.CreateBuilder(args);

// ── MVC + Session ────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();
builder.Services.AddSession(options =>
{
    options.IdleTimeout     = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ── Límite de carga (20 MB) ──────────────────────────────────────────────
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 20 * 1024 * 1024;
});
builder.WebHost.ConfigureKestrel(o =>
{
    o.Limits.MaxRequestBodySize = 20 * 1024 * 1024;
});

// ── Repositorio SQL Server ────────────────────────────────────────────────
var connStr = builder.Configuration.GetConnectionString("InventarioDB")
    ?? throw new InvalidOperationException(
        "Connection string 'InventarioDB' not found in appsettings.json");

builder.Services.AddScoped<InventarioRepository>(_ => new InventarioRepository(connStr));

// ─────────────────────────────────────────────────────────────────────────
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
