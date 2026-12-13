using System.Globalization;
using System.Text;
using System.Text.Json;
using Finance.Application.Planning;
using Finance.Application.Reporting;
using Finance.Application.Security;
using Finance.Domain.Planning;
using Finance.Domain.Extensions;
using Finance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Controllers;

[ApiController, Route("api/finance/reports/retail/{kind}")]
public sealed class RetailReportsController(FinanceDbContext db, ICurrentActor actor) : ControllerBase
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    static string Key(string kind, DateOnly month) => $"retail:{kind}:{month:yyyy-MM}";

    [HttpGet]
    public async Task<IActionResult> Get(string kind, string shopCode, string currency, DateOnly month, DateOnly? fromMonth, CancellationToken ct)
    {
        actor.RequireShop(shopCode); month=CommercialPlanning.Month(month); currency=CommercialPlanning.Currency(currency);
        var start=fromMonth is null ? new DateOnly(month.Year,1,1) : CommercialPlanning.Month(fromMonth.Value);
        if(start.Year!=month.Year || start>month) throw new ArgumentException("Khoảng tháng phải cùng năm và không đảo ngược.");
        var fields=RetailReporting.Fields(kind); var prefix=$"retail:{kind}:{month.Year}-";
        var sheets=await db.PlanningSheets.AsNoTracking().Where(x=>x.ShopCode==FinanceRules.Scope(shopCode) && x.Currency==currency && x.SheetKey.StartsWith(prefix)).ToListAsync(ct);
        var history=sheets.Where(x=>string.CompareOrdinal(x.SheetKey,Key(kind,start))>=0 && string.CompareOrdinal(x.SheetKey,Key(kind,month))<=0).OrderBy(x=>x.SheetKey).ToArray();
        var current=sheets.SingleOrDefault(x=>x.SheetKey==Key(kind,month));
        var document=current is null ? new RetailDocument([]) : JsonSerializer.Deserialize<RetailDocument>(current.Payload,Json)!;
        var monthly=history.Select(x=> new { month=x.SheetKey[^7..], rows=JsonSerializer.Deserialize<RetailDocument>(x.Payload,Json)!.Rows }).ToArray();
        var count=(month.Month-start.Month)+1;
        var accumulated=monthly.SelectMany(x=>x.rows.Select(r=>new { x.month, row=r })).GroupBy(x=>new { x.row.Category,x.row.Name }).Select(group=>
        {
            var values=fields.ToDictionary(f=>f.Key,f=>
            {
                var ordered=group.OrderBy(x=>x.month).ToArray();
                if(f.Key is "inventoryValue" or "agedInventoryValue") return ordered[^1].month==month.ToString("yyyy-MM") ? ordered[^1].row.Values.GetValueOrDefault(f.Key) : null;
                if(ordered.Any(x=>x.row.Values.GetValueOrDefault(f.Key) is null)) return null;
                if(f.Key=="averageInventoryValue") return ordered.Length != count ? null : ordered.Sum(x=>x.row.Values.GetValueOrDefault(f.Key)*DateTime.DaysInMonth(month.Year,int.Parse(x.month.AsSpan(5,2))))/(month.AddMonths(1).DayNumber-start.DayNumber);
                return ordered.Sum(x=>x.row.Values.GetValueOrDefault(f.Key));
            });
            return new RetailRow(group.Key.Category,group.Key.Name,string.Join("; ",group.Select(x=>x.month+": "+x.row.Evidence)),values);
        }).ToArray();
        // Aggregated evidence can exceed one input field's length; formula evaluation uses one source marker.
        var aggregateForCalculation=accumulated.Select(x=>x with { Evidence="Các bản nguồn tháng đã ghi nhận" }).ToArray();
        var end=month.AddMonths(1); var days=end.DayNumber-start.DayNumber;
        return Ok(new { kind,shopCode=FinanceRules.Scope(shopCode),currency,month,fromMonth=start,version=current?.Version??0,updatedAt=current?.UpdatedAt,updatedBy=current?.UpdatedBy,definitionVersion="retail-source-v1",sourceStatus=current is null?"Missing":"RecordedLocalSource",knownMonths=history.Length,totalMonths=count,
            fields,columns=RetailReporting.Columns(kind),document,rows=RetailReporting.Report(kind,document.Rows,DateTime.DaysInMonth(month.Year,month.Month)),
            accumulated=RetailReporting.Report(kind,aggregateForCalculation,days).Select((row,index)=>row with { Evidence=accumulated[index].Evidence }).ToArray(),monthly,
            sourceNote="Nguồn tổng hợp nhập tay có chứng từ, tách riêng journal. Tổng lũy kế chỉ gồm tháng đã lưu; không xác nhận đủ sổ kế toán. Số khách lũy kế là khách-tháng, không phải khách duy nhất. Tồn cuối kỳ dùng đúng snapshot tháng cuối; để trống khi chưa có." });
    }

    [HttpPut]
    public async Task<IActionResult> Put(string kind, RetailInput input, CancellationToken ct)
    {
        actor.RequireShop(input.ShopCode); actor.RequireRole("Maker","Controller","Admin");
        var month=CommercialPlanning.Month(input.Month); var currency=CommercialPlanning.Currency(input.Currency);
        var document=new RetailDocument(input.Rows); RetailReporting.Validate(kind,document);
        var key=Key(kind,month); var shop=FinanceRules.Scope(input.ShopCode);
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        var sheet=await db.PlanningSheets.SingleOrDefaultAsync(x=>x.ShopCode==shop&&x.Currency==currency&&x.SheetKey==key,ct);
        if((sheet?.Version??0)!=input.Version) throw new InvalidOperationException("Nguồn đã thay đổi. Tải lại trước khi lưu; chưa ghi đè dữ liệu.");
        var before=sheet?.Payload;
        if(sheet is null) { sheet=new PlanningSheet { ShopCode=shop,Currency=currency,SheetKey=key,Payload="",UpdatedBy=actor.UserName };db.Add(sheet); }
        sheet.Payload=JsonSerializer.Serialize(document,Json);sheet.Version++;sheet.UpdatedAt=DateTimeOffset.UtcNow;sheet.UpdatedBy=actor.UserName;
        db.Add(new FinanceExtensionAudit { ShopCode=shop,Action="RetailSourceSaved",Actor=actor.UserName,Evidence=JsonSerializer.Serialize(new {key,sheet.Version,before,after=document},Json) });
        await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);
        return Ok(new { sheet.Version,sheet.UpdatedAt });
    }

    [HttpGet("export.csv")]
    public async Task<IActionResult> Export(string kind,string shopCode,string currency,DateOnly month,DateOnly? fromMonth,CancellationToken ct)
    {
        var response=(OkObjectResult)await Get(kind,shopCode,currency,month,fromMonth,ct);
        var data=JsonSerializer.SerializeToElement(response.Value,Json);
        static string Cell(string text) => "\""+(text.TrimStart().Length>0&&"=+-@".Contains(text.TrimStart()[0])?"'":"")+text.Replace("\"","\"\"")+"\"";
        var columns=RetailReporting.Columns(kind);
        var lines=new List<string>{"definitionVersion,retail-source-v1",$"scope,{Cell(shopCode)},{Cell(currency)},{month:yyyy-MM}",$"knownMonths,{data.GetProperty("knownMonths").GetInt32()}","source,RecordedLocalSource","", "view,category,name,evidence,"+string.Join(',',columns.Select(x=>Cell(x.Key)))};
        foreach(var view in new[]{"rows","accumulated"}) foreach(var row in data.GetProperty(view).EnumerateArray())
            lines.Add(string.Join(',',new[]{Cell(view),Cell(row.GetProperty("category").GetString()!),Cell(row.GetProperty("name").GetString()!),Cell(row.GetProperty("evidence").GetString()!)}.Concat(columns.Select(f=>row.GetProperty("values").TryGetProperty(f.Key,out var v)&&v.ValueKind==JsonValueKind.Number?v.GetDecimal().ToString(CultureInfo.InvariantCulture):""))));
        return File(Encoding.UTF8.GetBytes("\uFEFF"+string.Join("\r\n",lines)),"text/csv; charset=utf-8",$"finance-{kind}-{month:yyyy-MM}.csv");
    }
}
public sealed record RetailInput(string ShopCode,string Currency,DateOnly Month,int Version,RetailRow[] Rows);
