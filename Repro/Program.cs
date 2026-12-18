using Repro.Client.Pages;
using Repro.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

// Holds the WebAssembly native runtime file, so the form can be posted twice before the
// runtime starts.
var hold = TimeSpan.FromSeconds(15);
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    if (path.StartsWith("/_framework/dotnet.native", StringComparison.Ordinal)
        && path.EndsWith(".wasm", StringComparison.Ordinal))
    {
        app.Logger.LogInformation("Holding {Path} for {Seconds}s", path, hold.TotalSeconds);
        // Keeps the file out of the browser cache, so every page load requests it and is held.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        await Task.Delay(hold, context.RequestAborted);
    }
    await next(context);
});

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Repro.Client._Imports).Assembly);

app.Run();
