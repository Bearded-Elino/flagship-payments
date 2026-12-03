using Ledger.Infrastructure.Modules;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLedgerModule(builder.Configuration.GetConnectionString("Default")!);

var app = builder.Build();

app.MapGet("/health", () => Results.Ok("ok"));

app.Run();
