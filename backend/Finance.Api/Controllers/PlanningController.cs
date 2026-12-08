using System.Globalization;
using System.Text.Json;
using Finance.Application.Planning;
using Finance.Application.Security;
using Finance.Domain.Planning;
using Finance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Controllers;

[ApiController, Route("api/finance/planning")]
public sealed class PlanningController(FinanceDbContext db, ICurrentActor actor) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpGet("cash")]
    public async Task<IActionResult> Cash(string shopCode, string currency, CancellationToken ct)
    {
        actor.RequireShop(shopCode);
        currency = CommercialPlanning.Currency(currency);
        var sheet = await FindAsync(shopCode, currency, "cash", ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var document = Read<CashPlan>(sheet) ?? new(monday, 0, 0, []);
        return Envelope(sheet, document, CommercialPlanning.Project(document, currency));
    }

    [HttpPut("cash")]
    public async Task<IActionResult> SaveCash(CashInput input, CancellationToken ct)
    {
        var currency = CommercialPlanning.Currency(input.Currency);
        var document = new CashPlan(input.WeekStart, input.OpeningBalance, input.MinimumBalance, input.Entries);
        var report = CommercialPlanning.Project(document, currency);
        var sheet = await SaveAsync(input.ShopCode, currency, "cash", input.Version, document, ct);
        return Envelope(sheet, document, report);
    }

    [HttpGet("daily")]
    public async Task<IActionResult> Daily(string shopCode, string currency, DateOnly month, CancellationToken ct)
    {
        actor.RequireShop(shopCode);
        currency = CommercialPlanning.Currency(currency);
        var sheet = await FindAsync(shopCode, currency, DailyKey(month), ct);
        var document = Read<DailyPlan>(sheet) ?? new(month, []);
        return Envelope(sheet, document, CommercialPlanning.Report(document, currency));
    }

    [HttpPut("daily")]
    public async Task<IActionResult> SaveDaily(DailyInputRequest input, CancellationToken ct)
    {
        var currency = CommercialPlanning.Currency(input.Currency);
        var document = new DailyPlan(input.Month, input.Rows);
        var report = CommercialPlanning.Report(document, currency);
        var sheet = await SaveAsync(input.ShopCode, currency, DailyKey(input.Month), input.Version, document, ct);
        return Envelope(sheet, document, report);
    }

    private static string DailyKey(DateOnly month) =>
        "daily:" + CommercialPlanning.Month(month).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private Task<PlanningSheet?> FindAsync(string shop, string currency, string key, CancellationToken ct)
    {
        var scope = FinanceRules.Scope(shop);
        return db.PlanningSheets.SingleOrDefaultAsync(row => row.ShopCode == scope &&
            row.Currency == currency && row.SheetKey == key, ct);
    }

    private async Task<PlanningSheet> SaveAsync<T>(string shop, string currency, string key, int version, T payload, CancellationToken ct)
    {
        actor.RequireShop(shop);
        actor.RequireRole("Maker", "Controller", "Admin");
        var existing = await FindAsync(shop, currency, key, ct);
        if ((existing?.Version ?? 0) != version)
            throw new InvalidOperationException("Kế hoạch đã thay đổi. Tải lại bản mới trước khi lưu.");
        var json = JsonSerializer.Serialize(payload, Json);
        var now = DateTimeOffset.UtcNow;
        var sheet = existing ?? new PlanningSheet
        {
            ShopCode = FinanceRules.Scope(shop), Currency = currency, SheetKey = key, Payload = json, UpdatedBy = actor.UserName
        };
        if (existing is null) db.PlanningSheets.Add(sheet);
        sheet.Payload = json;
        sheet.UpdatedBy = actor.UserName;
        sheet.UpdatedAt = now;
        sheet.Version++;
        await db.SaveChangesAsync(ct);
        return sheet;
    }

    private static T? Read<T>(PlanningSheet? sheet) where T : class =>
        sheet is null ? null : JsonSerializer.Deserialize<T>(sheet.Payload, Json);

    private OkObjectResult Envelope<T>(PlanningSheet? sheet, T document, object report) =>
        Ok(new { version = sheet?.Version ?? 0, updatedAt = sheet?.UpdatedAt, updatedBy = sheet?.UpdatedBy, document, report });
}

public sealed record CashInput(string ShopCode, string Currency, int Version, DateOnly WeekStart,
    decimal OpeningBalance, decimal MinimumBalance, CashEntry[] Entries);
public sealed record DailyInputRequest(string ShopCode, string Currency, int Version, DateOnly Month, DailyInput[] Rows);
