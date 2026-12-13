namespace Finance.Application.Reporting;

public sealed record RetailField(string Key, string Label, string Unit);
public sealed record RetailRow(string Category, string Name, string Evidence, Dictionary<string, decimal?> Values);
public sealed record RetailDocument(RetailRow[] Rows);
public sealed record RetailResult(string Category, string Name, string Evidence, Dictionary<string, decimal?> Values);

public static class RetailReporting
{
    static RetailField F(string key, string label, string unit="money") => new(key,label,unit);
    public static RetailField[] Fields(string kind) => kind switch
    {
        "channels" => [F("revenue","Doanh thu"),F("cogs","Giá vốn"),F("directCost","Chi phí trực tiếp"),F("visits","Lượt truy cập","count"),F("bills","Số bill","count")],
        "stores" => [F("revenue","Doanh thu"),F("cogs","Giá vốn"),F("operating","Chi phí vận hành"),F("depreciation","Khấu hao"),F("visits","Footfall","count"),F("bills","Số bill","count"),F("units","Sản phẩm","count"),F("area","Diện tích m²","number")],
        "inventory" => [F("revenue","Doanh thu"),F("cogs","Giá vốn"),F("units","Số lượng bán","count"),F("inventoryValue","Giá trị tồn cuối kỳ"),F("averageInventoryValue","Giá trị tồn bình quân"),F("agedInventoryValue","Giá trị tồn trên 90 ngày")],
        "customers" => [F("customers","Số khách trong tháng","count"),F("newCustomers","Khách mới","count"),F("revenue","Doanh thu"),F("returningRevenue","Doanh thu khách quay lại"),F("bills","Số bill","count")],
        _ => throw new ArgumentException("Loại báo cáo không hợp lệ.")
    };
    public static RetailField[] Columns(string kind) => [..Fields(kind), ..kind switch
    {
        "channels" => new[]{F("revenueShare","Tỷ trọng doanh thu","percent"),F("grossProfit","Lãi gộp"),F("grossMargin","Biên gộp","percent"),F("contribution","LN đóng góp"),F("contributionMargin","Biên đóng góp","percent"),F("conversion","Chuyển đổi","percent"),F("averageBill","Bill trung bình")},
        "stores" => new[]{F("grossProfit","Lãi gộp"),F("grossMargin","Biên gộp","percent"),F("ebitda","EBITDA cửa hàng"),F("profit","LN cửa hàng"),F("profitMargin","Biên LN","percent"),F("conversion","Chuyển đổi","percent"),F("averageBill","Bill trung bình"),F("unitsPerBill","SP/bill","number"),F("revenuePerVisit","Doanh thu/lượt"),F("revenuePerArea","Doanh thu/m²/tháng")},
        "inventory" => new[]{F("revenueShare","Tỷ trọng DT","percent"),F("grossProfit","Lãi gộp"),F("grossMargin","Biên gộp","percent"),F("grossProfitShare","Tỷ trọng lãi gộp","percent"),F("averagePrice","Giá bán TB"),F("inventoryDays","Ngày tồn kho","number"),F("agedShare","Tỷ lệ tồn >90 ngày","percent")},
        "customers" => new[]{F("customerShare","Tỷ trọng khách","percent"),F("revenueShare","Tỷ trọng DT","percent"),F("averageBill","Bill trung bình"),F("frequency","Tần suất mua","number"),F("returningShare","DT khách quay lại","percent")},
        _ => Array.Empty<RetailField>()
    }];

    public static void Validate(string kind, RetailDocument document)
    {
        var fields=Fields(kind).ToDictionary(x=>x.Key);
        if(document.Rows is null || document.Rows.Length>500) throw new ArgumentException("Tối đa 500 dòng mỗi tháng.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in document.Rows)
        {
            if(row is null || string.IsNullOrWhiteSpace(row.Category) || row.Category.Length>50 || string.IsNullOrWhiteSpace(row.Name) || row.Name.Length>150 || string.IsNullOrWhiteSpace(row.Evidence) || row.Evidence.Length>1000 || row.Values is null)
                throw new ArgumentException("Mỗi dòng cần nhóm, tên và tham chiếu nguồn hợp lệ.");
            if(!seen.Add(row.Category.Trim()+"/"+row.Name.Trim())) throw new ArgumentException("Trùng tên trong cùng nhóm.");
            foreach(var (key,value) in row.Values)
            {
                if(!fields.TryGetValue(key,out var field) || value is <0 or >1_000_000_000_000m || value is decimal v && (decimal.Round(v,2)!=v || field.Unit=="count" && decimal.Truncate(v)!=v))
                    throw new ArgumentException("Số liệu phải không âm, tối đa 2 số thập phân; số đếm phải nguyên. Không nhận chỉ số tự tính từ client.");
            }
            if(row.Values.GetValueOrDefault("newCustomers")>row.Values.GetValueOrDefault("customers") || row.Values.GetValueOrDefault("returningRevenue")>row.Values.GetValueOrDefault("revenue") || row.Values.GetValueOrDefault("agedInventoryValue")>row.Values.GetValueOrDefault("inventoryValue"))
                throw new ArgumentException("Thành phần không được vượt tổng nguồn tương ứng.");
        }
    }

    public static RetailResult[] Report(string kind, RetailRow[] rows, int days, int monthCount=1)
    {
        Validate(kind,new(rows));
        decimal? Sum(string category,string key) => rows.Where(x=>x.Category==category).All(x=>x.Values.GetValueOrDefault(key) is not null) ? rows.Where(x=>x.Category==category).Sum(x=>x.Values.GetValueOrDefault(key)) : null;
        return rows.Select(row=>
        {
            var v=new Dictionary<string,decimal?>(row.Values);
            decimal? Get(string key)=>v.GetValueOrDefault(key);
            decimal? Ratio(decimal? a,decimal? b,decimal scale=1)=>b is null or 0 ? null : a/b*scale;
            v["grossProfit"]=Get("revenue")-Get("cogs");
            v["grossMargin"]=Ratio(Get("grossProfit"),Get("revenue"),100);
            v["revenueShare"]=Ratio(Get("revenue"),Sum(row.Category,"revenue"),100);
            v["grossProfitShare"]=Ratio(Get("grossProfit"),Sum(row.Category,"revenue")-Sum(row.Category,"cogs"),100);
            v["contribution"]=Get("grossProfit")-Get("directCost");
            v["contributionMargin"]=Ratio(Get("contribution"),Get("revenue"),100);
            v["ebitda"]=Get("grossProfit")-Get("operating");
            v["profit"]=Get("ebitda")-Get("depreciation");
            v["profitMargin"]=Ratio(Get("profit"),Get("revenue"),100);
            v["conversion"]=Ratio(Get("bills"),Get("visits"),100);
            v["averageBill"]=Ratio(Get("revenue"),Get("bills"));
            v["unitsPerBill"]=Ratio(Get("units"),Get("bills"));
            v["revenuePerVisit"]=Ratio(Get("revenue"),Get("visits"));
            v["revenuePerArea"]=Ratio(Get("revenue"),Get("area")*monthCount);
            v["averagePrice"]=Ratio(Get("revenue"),Get("units"));
            v["inventoryDays"]=Ratio(Get("averageInventoryValue"),Get("cogs"),days);
            v["agedShare"]=Ratio(Get("agedInventoryValue"),Get("inventoryValue"),100);
            v["customerShare"]=Ratio(Get("customers"),Sum(row.Category,"customers"),100);
            v["frequency"]=Ratio(Get("bills"),Get("customers"));
            v["returningShare"]=Ratio(Get("returningRevenue"),Get("revenue"),100);
            return new RetailResult(row.Category,row.Name,row.Evidence,v);
        }).ToArray();
    }
}
