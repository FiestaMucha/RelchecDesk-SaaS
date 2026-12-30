using RelchecDesk_SaaS.Services;
using RelchecDesk_SaaS.Components;

var builder = WebApplication.CreateBuilder(args);

// Registrar el servicio de Firebase para consumo HTTP
builder.Services.AddHttpClient<FirebaseService>();

// Registrar el servicio de sesión de la empresa autenticada
builder.Services.AddScoped<TenantSessionService>();

// Registrar el servicio de Firebase para consumo HTTP
builder.Services.AddHttpClient<FirebaseService>();

// Agregar servicios de Razor Components para Blazor Server
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();