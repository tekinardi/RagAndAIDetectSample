using MyAiChatApp.WebUI.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpClient("WebAPI", client =>
{
    var webApiUrl = builder.Configuration["WebApi:BaseUrl"] ?? "http://localhost:5071";
    client.BaseAddress = new Uri(webApiUrl.EndsWith("/") ? webApiUrl : webApiUrl + "/");
    client.Timeout = TimeSpan.FromMinutes(10); // Zaman aşımı süresini 10 dakikaya çıkardım
});


var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
