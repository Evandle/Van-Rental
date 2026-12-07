using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using VanRental.Web;
using VanRental.Web.Models;
using VanRental.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// ---- Settings (wwwroot/appsettings.json, overridden by appsettings.Development.json) ----
var supabaseSettings = new SupabaseSettings(
    Url: (builder.Configuration["Supabase:Url"] ?? string.Empty).Trim().TrimEnd('/'),
    PublishableKey: (builder.Configuration["Supabase:PublishableKey"] ?? string.Empty).Trim());
supabaseSettings.Validate();   // stops the app with a plain message if something is wrong

builder.Services.AddSingleton(supabaseSettings);
builder.Services.AddSingleton(new AppSettings(
    CurrencyCode: builder.Configuration["App:CurrencyCode"] ?? "PHP",
    CurrencySymbol: builder.Configuration["App:CurrencySymbol"] ?? "₱"));

// ---- Supabase client: one instance for the whole app ----
builder.Services.AddSingleton(sp => new Supabase.Client(
    supabaseSettings.Url,
    supabaseSettings.PublishableKey,
    new Supabase.SupabaseOptions
    {
        AutoConnectRealtime = false,   // we do not use Realtime
        // Keeps the session in the browser's local storage so a page refresh does not sign the user out.
        SessionHandler = new LocalStorageSessionHandler((IJSInProcessRuntime)sp.GetRequiredService<IJSRuntime>())
    }));

// ---- Services (pages call these, never the Supabase client) ----
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISessionExpiredHandler, SessionExpiredHandler>();
builder.Services.AddScoped<IDbCall, DbCall>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAvailabilityService, AvailabilityService>();
builder.Services.AddScoped<IReservationService, ReservationService>();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
builder.Services.AddScoped<IVehicleAdminService, VehicleAdminService>();
builder.Services.AddScoped<IReservationAdminService, ReservationAdminService>();
builder.Services.AddScoped<IPaymentAdminService, PaymentAdminService>();
builder.Services.AddScoped<ICustomerAdminService, CustomerAdminService>();
builder.Services.AddScoped<IReportService, ReportService>();

// ---- Who is signed in, and with what role (drives navigation and page guards only) ----
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<SupabaseAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(
    sp => sp.GetRequiredService<SupabaseAuthenticationStateProvider>());

var host = builder.Build();

// Initialise the client once, before the first page appears: loads the saved session, if any, and refreshes it.
try
{
    await host.Services.GetRequiredService<Supabase.Client>().InitializeAsync();
}
catch (Exception ex)
{
    // A saved session that can no longer be used (expired or revoked) must not stop the app.
    Console.WriteLine($"Could not restore the saved session, starting signed out ({ex.GetType().Name}).");
    await host.Services.GetRequiredService<IJSRuntime>()
        .InvokeVoidAsync("localStorage.removeItem", LocalStorageSessionHandler.StorageKey);
}

await host.RunAsync();
