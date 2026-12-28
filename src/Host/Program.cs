using Ledger.Contracts;
using Ledger.Contracts.Interfaces;
using Ledger.Infrastructure.Modules;
using Microsoft.AspNetCore.Mvc;
using Payments.Contracts;
using Payments.Contracts.Interfaces;
using Payments.Infrastructure.Modules;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
builder.Services.AddLedgerModule(connectionString);
builder.Services.AddPaymentsModule(connectionString);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

static int? StatusFor(Exception ex) => ex switch
{
    AccountNotFoundException or TransferNotFoundException => StatusCodes.Status404NotFound,
    DuplicateReferenceException or TransferInProgressException => StatusCodes.Status409Conflict,
    InsufficientFundsException or CurrencyMismatchException or IdempotencyKeyReusedException
        => StatusCodes.Status422UnprocessableEntity,
    ArgumentException => StatusCodes.Status400BadRequest,
    _ => null
};

app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex) when (StatusFor(ex) is { } status)
    {
        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

app.MapGet("/health", () => Results.Ok("ok"));

app.MapPost("/transfers", async (
    IPaymentsService payments,
    [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
    CreateTransferRequest request,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(idempotencyKey))
        return Results.BadRequest(new { error = "The Idempotency-Key header is required." });

    var result = await payments.CreateTransferAsync(new CreateTransferCommand(
        idempotencyKey, request.FromAccountId, request.ToAccountId, request.Amount, request.Currency), ct);

    return result.IsReplay
        ? Results.Ok(result.Transfer)
        : Results.Created($"/transfers/{result.Transfer.TransferId}", result.Transfer);
}).WithTags("Payments");

app.MapGet("/transfers/{id:guid}", async (IPaymentsService payments, Guid id, CancellationToken ct) =>
    Results.Ok(await payments.GetTransferAsync(id, ct))).WithTags("Payments");

if (app.Configuration.GetValue<bool>("DevTools:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();

    var dev = app.MapGroup("/dev/ledger").WithTags("Ledger (dev only)");

    dev.MapPost("/accounts", async (ILedgerService ledger, CreateAccountCommand cmd, CancellationToken ct) =>
        Results.Ok(await ledger.CreateAccountAsync(cmd, ct)));

    dev.MapGet("/accounts/{id:guid}/balance", async (ILedgerService ledger, Guid id, CancellationToken ct) =>
        Results.Ok(await ledger.GetBalanceAsync(id, ct)));

    dev.MapPost("/transfers", async (ILedgerService ledger, PostTransferCommand cmd, CancellationToken ct) =>
        Results.Ok(await ledger.PostTransferAsync(cmd, ct)));
}

app.Run();

public sealed record CreateTransferRequest(Guid FromAccountId, Guid ToAccountId, long Amount, string Currency);