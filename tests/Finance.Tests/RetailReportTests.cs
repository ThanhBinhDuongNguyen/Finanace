using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finance.Application.Reporting;

namespace Finance.Tests;
public sealed class RetailReportTests
{
    static HttpClient Client(FinanceFactory factory) { var client=factory.CreateClient();client.DefaultRequestHeaders.Add("X-Finance-Client","web");return client; }
    static async Task Login(HttpClient client,string user)=>(await client.PostAsJsonAsync("/api/auth/login",new {username=user,password="FinanceDemo!2026"})).EnsureSuccessStatusCode();
    [Fact]
    public void FormulasRespectUnknownZeroDenominatorsAndSeparateCustomerBreakdowns()
    {
        RetailRow Row(string category,string name,decimal? revenue,decimal? cogs,decimal? visits) => new(category,name,"source",new(){["revenue"]=revenue,["cogs"]=cogs,["bills"]=10,["visits"]=visits});
        var report=RetailReporting.Report("channels",[Row("A","one",100,40,100),Row("A","two",300,null,0),Row("B","separate",1000,200,200)],30);
        Assert.Equal(25m,report[0].Values["revenueShare"]);
        Assert.Equal(60m,report[0].Values["grossProfit"]);
        Assert.Equal(10m,report[0].Values["conversion"]);
        Assert.Null(report[1].Values["grossProfit"]);
        Assert.Null(report[1].Values["conversion"]);
        Assert.Equal(100m,report[2].Values["revenueShare"]);
        Assert.Throws<ArgumentException>(()=>RetailReporting.Validate("channels",new([Row("A","duplicate",1,1,1),Row("a","DUPLICATE",1,1,1)])));
        Assert.Throws<ArgumentException>(()=>RetailReporting.Validate("channels",new([new("A","bad","source",new(){["conversion"]=100})])));
    }
    [Fact]
    public async Task EditableSourcesPersistWithVersionScopeRolesAndCsvParity()
    {
        await using var factory=new FinanceFactory();using var client=Client(factory);await Login(client,"maker");
        const string path="/api/finance/reports/retail/stores";
        string Query(string month,string shop="TIKTOK-HCM")=>$"?shopCode={shop}&currency=VND&month={month}-01";
        var empty=await client.GetFromJsonAsync<JsonElement>(path+Query("2026-12"));
        Assert.Equal("Missing",empty.GetProperty("sourceStatus").GetString());
        object Input(string month,int version,decimal revenue)=>new {shopCode="TIKTOK-HCM",currency="VND",month=month+"-01",version,rows=new[]{new {category="Chung",name="=store",evidence="invoice-source",values=new Dictionary<string,decimal?>{["revenue"]=revenue,["cogs"]=40,["operating"]=10,["depreciation"]=5,["bills"]=10,["visits"]=100,["units"]=20,["area"]=10}}}};
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync(path,Input("2026-11",0,100))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync(path,Input("2026-12",0,200))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync(path,Input("2026-12",0,999))).StatusCode);
        var report=await client.GetFromJsonAsync<JsonElement>(path+Query("2026-12"));
        Assert.Equal(2,report.GetProperty("knownMonths").GetInt32());
        Assert.Equal(12,report.GetProperty("totalMonths").GetInt32());
        Assert.Equal(145m,report.GetProperty("rows")[0].GetProperty("values").GetProperty("profit").GetDecimal());
        Assert.Equal(300m,report.GetProperty("accumulated")[0].GetProperty("values").GetProperty("revenue").GetDecimal());
        Assert.Equal(15m,report.GetProperty("accumulated")[0].GetProperty("values").GetProperty("revenuePerArea").GetDecimal());
        var csv=await client.GetStringAsync(path+"/export.csv"+Query("2026-12"));Assert.Contains("retail-source-v1",csv);Assert.Contains("'=store",csv);Assert.Contains("invoice-source",csv);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(path+Query("2026-12","SHOPEE-HCM"))).StatusCode);
        await Login(client,"viewer");Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync(path,Input("2026-12",1,999))).StatusCode);
        await Login(client,"maker");
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PutAsJsonAsync(path,Input("2026-12",1,-1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync(path+Query("2026-12")+"&fromMonth=2027-01-01")).StatusCode);
    }
}
