using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
namespace Finance.Tests;
public sealed class ReconciliationReworkTests
{
    static HttpClient Client(FinanceFactory f){var c=f.CreateClient();c.DefaultRequestHeaders.Add("X-Finance-Client","web");return c;}
    static async Task Login(HttpClient c,string user)=>(await c.PostAsJsonAsync("/api/auth/login",new{username=user,password="FinanceDemo!2026"})).EnsureSuccessStatusCode();
    static async Task<JsonElement> Post(HttpClient c,string path,object body){var r=await c.PostAsJsonAsync(path,body);Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return r.StatusCode==HttpStatusCode.NoContent?default:await r.Content.ReadFromJsonAsync<JsonElement>();}
    [Fact]
    public async Task DisputedCaseCanBeReallocatedWithHistoryAndOnlyCurrentVersionCanBeConfirmed()
    {
        await using var f=new FinanceFactory();using var c=Client(f);await Login(c,"maker");
        await Post(c,"/api/finance/import-batches",new{sourceType="MarketplaceStatement",shopCode="TIKTOK-HCM",currency="VND",period="2026-12-01",importedBy="maker",lines=new[]{new{externalId="RW-LINE",amount=100,occurredOn="2026-12-10",businessType="Revenue"}}});
        var imports=await c.GetFromJsonAsync<JsonElement>("/api/finance/import-batches");var line=imports[0].GetProperty("lines")[0].GetProperty("id").GetString();
        var order=await Post(c,"/api/finance/extensions/orders",new{externalId="RW-ORDER-LINE",orderId="RW-ORDER",shopCode="TIKTOK-HCM",legalEntity="DEMO",channel="TIKTOK",currency="VND",sku="TEST",skuGroup="Accessories",quantity=1,netAmount=100,occurredOn="2026-12-10",evidence="Delivered source"});
        foreach(var name in new[]{"RW-PAYOUT","RW-SECOND"})await Post(c,"/api/finance/reconciliation/payouts",new{externalId=name,shopCode="TIKTOK-HCM",currency="VND",amount=name=="RW-PAYOUT"?100:60,payoutOn="2026-12-10"});
        foreach(var name in new[]{"RW-A","RW-B"})await Post(c,"/api/finance/reconciliation/bank-transactions",new{externalId=name,shopCode="TIKTOK-HCM",currency="VND",amount=100,creditedOn="2026-12-11"});
        var payouts=(await c.GetFromJsonAsync<JsonElement>("/api/finance/reconciliation/payouts")).EnumerateArray().ToArray();var banks=(await c.GetFromJsonAsync<JsonElement>("/api/finance/reconciliation/bank-transactions")).EnumerateArray().ToArray();
        string Id(JsonElement[] rows,string name)=>rows.Single(x=>x.GetProperty("externalId").GetString()==name).GetProperty("id").GetString()!;
        var payout=Id(payouts,"RW-PAYOUT");var a=Id(banks,"RW-A");var b=Id(banks,"RW-B");
        object Command(int version,decimal first,decimal second=0)=>new{payoutId=payout,bankTransactionId=a,tolerance=0,evidence="Original bank rows",proposedBy="spoof",reason="Confirmed split source",expectedVersion=version,banks=second==0?new[]{new{bankTransactionId=a,amount=first}}:new[]{new{bankTransactionId=a,amount=first},new{bankTransactionId=b,amount=second}},allocations=new[]{new{importLineId=line,amount=100,orderLineId=order.GetProperty("id").GetString()}}};
        var initial=await Post(c,"/api/finance/reconciliation/cases",Command(0,60));var id=initial.GetProperty("id").GetString();Assert.Equal("Disputed",initial.GetProperty("status").GetString());
        var updated=await c.PutAsJsonAsync($"/api/finance/reconciliation/cases/{id}",Command(1,40,60));Assert.True(updated.IsSuccessStatusCode,await updated.Content.ReadAsStringAsync());var draft=await updated.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("Candidate",draft.GetProperty("status").GetString());Assert.Equal(2,draft.GetProperty("version").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict,(await c.PutAsJsonAsync($"/api/finance/reconciliation/cases/{id}",Command(1,40,60))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await c.PutAsJsonAsync($"/api/finance/reconciliation/cases/{id}",Command(2,150))).StatusCode);
        await Post(c,"/api/finance/reconciliation/cases",new{payoutId=Id(payouts,"RW-SECOND"),bankTransactionId=a,tolerance=0,evidence="Remaining source",proposedBy="maker",reason="Released old allocation",banks=new[]{new{bankTransactionId=a,amount=60}}});
        await Login(c,"checker");Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync($"/api/finance/reconciliation/cases/{id}/confirm?expectedVersion=1","checker")).StatusCode);
        var matched=await Post(c,$"/api/finance/reconciliation/cases/{id}/confirm?expectedVersion=2","spoofed");Assert.Equal("FullyMatched",matched.GetProperty("status").GetString());Assert.Equal(3,matched.GetProperty("version").GetInt32());
        var ledger=await c.GetFromJsonAsync<JsonElement>("/api/finance/reports/ledger?shopCode=TIKTOK-HCM&currency=VND&period=2026-12-01");Assert.Equal(100,ledger.GetProperty("receivedCash").GetDecimal());
        await Login(c,"maker");Assert.Equal(HttpStatusCode.Conflict,(await c.PutAsJsonAsync($"/api/finance/reconciliation/cases/{id}",Command(3,40,60))).StatusCode);
        var audit=(await c.GetFromJsonAsync<JsonElement>("/api/finance/extensions/audit?shopCode=TIKTOK-HCM")).EnumerateArray().Where(x=>x.GetProperty("action").GetString()=="ReconciliationReworked").ToArray();Assert.Single(audit);Assert.Contains("before",audit[0].GetProperty("evidence").GetString());Assert.Contains("after",audit[0].GetProperty("evidence").GetString());
        await Login(c,"viewer");Assert.Equal(HttpStatusCode.Forbidden,(await c.PutAsJsonAsync($"/api/finance/reconciliation/cases/{id}",Command(3,40,60))).StatusCode);
    }
}
