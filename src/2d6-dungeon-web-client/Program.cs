using Microsoft.FluentUI.AspNetCore.Components;
using c5m._2d6Dungeon.web.Components;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.UI;
using c5m._2d6Dungeon.UI.Files;
using c5m._2d6Dungeon.UI.Components;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
    
builder.Services.AddFluentUIComponents();

// What the shared UI library needs from its host.
builder.Services.AddSingleton(new HostInfo(AppVersion.From(typeof(Program).Assembly)));
builder.Services.AddSingleton(new RouteAssemblies([typeof(Program).Assembly]));

builder.Services.AddHttpClient<D6Service>(client =>
{
    client.BaseAddress = new("https+http://dab");
});
builder.Services.AddScoped<ID6Service>(sp => sp.GetRequiredService<D6Service>());
builder.Services.AddScoped<ISaveImporter>(sp => sp.GetRequiredService<D6Service>());
builder.Services.AddBrowserFileExchange();

var app = builder.Build();

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Routes).Assembly);

app.Run();
