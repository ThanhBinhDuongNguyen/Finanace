using System.Text.Json;
using Finance.Application.Reporting;
using Finance.Domain.Planning;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence;
public static class RetailDemoSeed
{
    public static async Task InitializeAsync(FinanceDbContext db)
    {
        foreach(var kind in new[]{"channels","stores","inventory","customers"}) foreach(var month in new[]{11,12})
        {
            var key=$"retail:{kind}:2026-{month:00}";
            if(await db.PlanningSheets.IgnoreQueryFilters().AnyAsync(x=>x.ShopCode=="TIKTOK-HCM"&&x.Currency=="VND"&&x.SheetKey==key)) continue;
            var values=new Dictionary<string,decimal?> { ["revenue"]=month==11?1_000_000:1_200_000,["cogs"]=500_000,["directCost"]=100_000,["operating"]=100_000,["depreciation"]=20_000,["visits"]=100,["bills"]=20,["units"]=30,["area"]=40,["inventoryValue"]=2_000_000,["averageInventoryValue"]=1_500_000,["agedInventoryValue"]=200_000,["customers"]=15,["newCustomers"]=5,["returningRevenue"]=700_000 };
            var row=new RetailRow(kind=="customers"?"Tuổi":"Chung",kind switch { "channels"=>"[DEMO] TikTok Shop","stores"=>"[DEMO] Cửa hàng HCM","inventory"=>"[DEMO] Phụ kiện",_=>"[DEMO] 18–24" },"Fictional local demo 2026; không phải dữ liệu kinh doanh",RetailReporting.Fields(kind).ToDictionary(f=>f.Key,f=>values[f.Key]));
            var document=new RetailDocument([row]);RetailReporting.Validate(kind,document);
            db.Add(new PlanningSheet { ShopCode="TIKTOK-HCM",Currency="VND",SheetKey=key,Payload=JsonSerializer.Serialize(document,new JsonSerializerOptions(JsonSerializerDefaults.Web)),Version=1,UpdatedBy="retail-demo-v1",UpdatedAt=DateTimeOffset.UtcNow });
        }
        await db.SaveChangesAsync();
    }
}
