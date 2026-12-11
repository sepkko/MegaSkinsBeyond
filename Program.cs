using MegaSkins.Services;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddMemoryCache();

const string UserAgent = "MegaSkins/1.0 (+https://github.com/Megalodon-sharky/MegaSkins)";

builder.Services.AddHttpClient(HttpClients.Mojang, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

builder.Services.AddHttpClient(HttpClients.ElyBy, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

builder.Services.AddHttpClient(HttpClients.TLauncher, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

builder.Services.AddHttpClient(HttpClients.Skmedix, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);

    client.DefaultRequestHeaders.UserAgent.Clear();
    client.DefaultRequestHeaders.UserAgent.ParseAdd("sklauncher/3.2");
});

builder.Services.AddHttpClient(HttpClients.Textures, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

// Order matters: the first source that answers wins.
// Mojang is primary; Ely.by covers names that only exist there.
builder.Services.AddSingleton<ISkinSource, MojangService>();
builder.Services.AddSingleton<ISkinSource, ElyByService>();
builder.Services.AddSingleton<ISkinSource, TLauncherService>();
builder.Services.AddSingleton<ISkinSource, SkmedixService>();
builder.Services.AddSingleton<ISkinService, SkinService>();

builder.Services.AddScoped<IImageProcessingService, ImageProcessingService>();

var app = builder.Build();

app.Use(async (context, next) =>
{
    var version = Assembly.GetEntryAssembly()
        ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
        ?.InformationalVersion;

    if (!string.IsNullOrEmpty(version) && version.Contains('+'))
    {
        version = version.Split('+')[0];
    }

    context.Response.Headers.Append("X-MegaSkins-Version", version ?? "0.0.0");
    await next();
});

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();

app.Run();
