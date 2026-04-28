using Microsoft.Extensions.AI;
using OpenAI;
using Microsoft.EntityFrameworkCore;

using MyAiChatApp.Application.Abstractions;
using MyAiChatApp.Infrastructure.Agents;
using MyAiChatApp.Infrastructure.Data;
using MyAiChatApp.Infrastructure.Services;
using MyAiChatApp.Infrastructure.VectorStore;

var builder = WebApplication.CreateBuilder(args);

// Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Host=localhost;Database=MyAiChatApp;Username=postgres;Password=password";

var source = builder.Configuration["AIProvider:Source"] ?? "cloud";
var section = $"AIProvider:{(source == "local" ? "Local" : "Cloud")}";

var apiKey        = builder.Configuration[$"{section}:ApiKey"] ?? "DEMO_KEY";
var endpoint      = builder.Configuration[$"{section}:Endpoint"] ?? "https://api.openai.com/v1/";
var modelId       = builder.Configuration[$"{section}:ModelId"] ?? "gpt-4o";
var visionModelId = builder.Configuration[$"{section}:VisionModelId"] ?? modelId;
var embeddingModelId  = builder.Configuration[$"{section}:EmbeddingModelId"] ?? "text-embedding-3-small";
var embeddingDimensions = builder.Configuration.GetValue<int>($"{section}:EmbeddingDimensions", 1536);

// Add DB
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, x => x.UseVector()));

// AI Clients
var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(endpoint) };
var credential    = new System.ClientModel.ApiKeyCredential(apiKey);

var openAiClient = new OpenAIClient(credential, clientOptions);

builder.Services.AddSingleton<IChatClient>(_ =>
    new OpenAI.Chat.ChatClient(modelId, credential, clientOptions).AsIChatClient());

builder.Services.AddKeyedSingleton<IChatClient>("vision", (_, _) =>
    new OpenAI.Chat.ChatClient(visionModelId, credential, clientOptions).AsIChatClient());

builder.Services.AddEmbeddingGenerator(
    openAiClient.GetEmbeddingClient(embeddingModelId)
        .AsIEmbeddingGenerator(embeddingDimensions));

builder.Services.AddHttpClient();

// Domain/Application/Infrastructure Services
builder.Services.AddScoped<IVectorStoreService, PgVectorStoreService>();
builder.Services.AddScoped<IDocumentProcessor, DoclingDocumentProcessor>();
builder.Services.AddScoped<IAiAgent, SkAgentService>();
builder.Services.AddScoped<IAiVisionAnalyzer, AiVisionAnalyzer>();

// API Support
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");

app.MapControllers();

//using (var scope = app.Services.CreateScope())
//{
//    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
//    db.Database.Migrate();
//}

app.Run();
